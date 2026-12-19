using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum GuardState { Patrol, Investigate, Chase, Stunned, KnockedOut }

/// <summary>
/// Patrol -> Investigate -> Chase -> Stunned -> KnockedOut.
/// Uses a baked NavMesh when present, otherwise walks straight and slides along walls.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class GuardAI : MonoBehaviour, IShootable, IResettable
{
    public static readonly List<GuardAI> All = new List<GuardAI>();

    const float EyeHeight = 1.55f, ViewRange = 8f, ViewAngle = 62f;
    const float PatrolSpeed = 1.7f, InvestigateSpeed = 2.5f, ChaseSpeed = 4.3f;
    const float RadioDelay = 2f, RadioRadius = 18f, LoseSightTime = 3f;
    const float StrikeRange = 1.5f, StrikeWindup = 0.5f, StrikeRecover = 0.9f;
    const float MaxHealth = 2f;

    static readonly Color Amber = new Color(1f, 0.7f, 0.1f, 0.2f);
    static readonly Color Orange = new Color(1f, 0.42f, 0.05f, 0.28f);
    static readonly Color Crimson = new Color(0.86f, 0.08f, 0.16f, 0.34f);

    [SerializeField] Transform[] waypoints;
    [SerializeField] float waypointPause = 1.2f;

    CharacterController controller;
    OperatorRig rig;
    VisionCone cone;
    GameObject marker, alertPip;
    Light flashlight;
    NavMeshPath path;

    Vector3 spawnPosition, investigatePoint, lastKnown;
    Quaternion spawnRotation;
    readonly List<Vector3> route = new List<Vector3>();
    int routeIndex;
    float suspicion, health, stateTimer, pauseTimer, chaseTimer, unseenTimer, windup, strikeReadyAt, openUntil, repathAt, speed;
    bool radioed, wounded, alarmRaised; // alarmRaised: one alert per incident, not per re-acquire

    public GuardState State { get; private set; }
    public bool IsKnockedOut => State == GuardState.KnockedOut;
    public bool BodyDiscovered { get; private set; }
    public bool CanBeTakenDown => State == GuardState.Patrol || State == GuardState.Investigate;
    public Vector3 Center => transform.position + Vector3.up * (IsKnockedOut ? 0.25f : 1f);
    public float Suspicion => suspicion;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearAll() => All.Clear();

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.height = 1.8f;
        controller.radius = 0.32f;
        controller.skinWidth = 0.03f;
        controller.center = new Vector3(0f, 0.93f, 0f);

        rig = new GameObject("Guard Rig").AddComponent<OperatorRig>();
        rig.transform.SetParent(transform, false);
        rig.Build(false, new Color(0.2f, 0.22f, 0.3f));
        cone = VisionCone.Create(name + " Vision");

        // Real flashlight matched to the vision cone, so the lit pool is what the guard can see.
        flashlight = VisualKit.Pivot(transform, "Flashlight Beam", new Vector3(0f, 1.18f, 0.5f)).gameObject.AddComponent<Light>();
        flashlight.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
        flashlight.type = LightType.Spot;
        flashlight.color = new Color(1f, 0.93f, 0.76f);
        flashlight.range = ViewRange;
        flashlight.spotAngle = ViewAngle;
        flashlight.innerSpotAngle = ViewAngle * 0.6f;
        flashlight.intensity = 28f;
        flashlight.shadows = LightShadows.Hard;

        alertPip = VisualKit.Part(PrimitiveType.Sphere, transform, "Alert Pip", new Vector3(0f, 2.2f, 0f), Vector3.one * 0.14f,
            VisualKit.Glow(Color.white)).gameObject;

        path = new NavMeshPath();
        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
        health = MaxHealth;
        Registry.Add(this);
    }

    void OnEnable()
    {
        All.Add(this);
        SoundRipple.NoiseEmitted += OnNoise;
        if (cone != null) cone.SetVisible(!IsKnockedOut);
    }

    void OnDisable()
    {
        All.Remove(this);
        SoundRipple.NoiseEmitted -= OnNoise;
        if (cone != null) cone.SetVisible(false);
        ClearMarker();
    }

    void OnDestroy()
    {
        Registry.Remove(this);
        if (cone != null) Destroy(cone.gameObject);
    }

    void Update()
    {
        if (HeistGameManager.IsOver || Time.deltaTime <= 0f) { rig.SetPose(IsKnockedOut ? RigPosture.Down : RigPosture.Stand, 0f); return; }
        speed = 0f;
        if (IsKnockedOut) { rig.SetPose(RigPosture.Down, 0f); return; }

        if (State == GuardState.Stunned) UpdateStunned();
        else
        {
            Perceive();
            LookForBodies();
            switch (State)
            {
                case GuardState.Patrol: UpdatePatrol(); break;
                case GuardState.Investigate: UpdateInvestigate(); break;
                case GuardState.Chase: UpdateChase(); break;
            }
        }
        rig.SetPose(RigPosture.Stand, speed);
    }

    void LateUpdate()
    {
        bool active = !IsKnockedOut;
        cone.SetVisible(active);
        flashlight.enabled = active;
        alertPip.SetActive(active && (State != GuardState.Patrol || suspicion > 0.05f));
        if (!active) return;

        Color color = State == GuardState.Chase ? Crimson : State == GuardState.Patrol ? Amber : Orange;
        if (State == GuardState.Stunned) color = new Color(0.4f, 0.7f, 1f, 0.12f);
        cone.Draw(transform.position + Vector3.up * 1f, transform.forward, transform.position.y, ViewRange, ViewAngle, color, transform);

        // Pip flashes white during a strike wind-up: the parry / roll cue.
        var pip = alertPip.GetComponent<Renderer>().sharedMaterial;
        pip.color = windup > 0f ? Color.white : new Color(color.r, color.g, color.b, 1f);
        alertPip.transform.localScale = Vector3.one * (windup > 0f ? 0.3f : 0.14f);
    }

    // ---------- Perception ----------

    /// <summary>True if the point is inside the cone and not blocked by level geometry.</summary>
    public bool CanSee(Vector3 point, float range)
    {
        Vector3 eye = transform.position + Vector3.up * EyeHeight;
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        if (flat.magnitude > range || Vector3.Angle(transform.forward, flat) > ViewAngle * 0.5f) return false;
        return WorldQuery.HasLineOfSight(eye, point, transform);
    }

    bool SeesPlayer(out float closeness)
    {
        closeness = 0f;
        PlayerController p = PlayerController.Instance;
        if (p == null) return false;
        float range = ViewRange * p.Visibility;
        Vector3 feet = p.transform.position;
        if (!CanSee(feet + Vector3.up * (p.Height * 0.9f), range) && !CanSee(feet + Vector3.up * (p.Height * 0.5f), range)) return false;
        closeness = 1f - Mathf.Clamp01(Vector3.Distance(transform.position, feet) / ViewRange);
        return true;
    }

    void Perceive()
    {
        PlayerController p = PlayerController.Instance;
        if (SeesPlayer(out float closeness))
        {
            lastKnown = p.transform.position;
            unseenTimer = 0f;
            if (State == GuardState.Chase) return;
            // A shadow alcove only shrinks sight range; once you are seen at arm's length it fills normally.
            suspicion += Time.deltaTime * (p.InShadow ? 1f : p.Visibility) * Mathf.Lerp(0.7f, 3f, closeness);
            if (suspicion >= 1f) EnterChase();
            else if (suspicion > 0.35f) Investigate(lastKnown);
        }
        else
        {
            unseenTimer += Time.deltaTime;
            if (State != GuardState.Chase) suspicion = Mathf.MoveTowards(suspicion, 0f, Time.deltaTime * 0.35f);
        }
    }

    void LookForBodies()
    {
        if (State == GuardState.Chase) return;
        foreach (GuardAI other in All)
        {
            if (other == this || !other.IsKnockedOut || other.BodyDiscovered) continue;
            if (!CanSee(other.Center, ViewRange)) continue;
            other.BodyDiscovered = true;
            if (HeistGameManager.Instance != null) HeistGameManager.Instance.RegisterAlert();
            Investigate(other.transform.position);
        }
    }

    void OnNoise(NoiseEvent noise)
    {
        if (IsKnockedOut || State == GuardState.Stunned || noise.Source == gameObject) return;
        if (Vector3.Distance(transform.position, noise.Position) > noise.Radius) return;
        if (State == GuardState.Chase)
        {
            if (PlayerController.Instance != null && noise.Source == PlayerController.Instance.gameObject) lastKnown = noise.Position;
            return;
        }
        Investigate(noise.Position);
    }

    // ---------- State transitions ----------

    public void Investigate(Vector3 point)
    {
        if (IsKnockedOut || State == GuardState.Stunned || State == GuardState.Chase) return;
        State = GuardState.Investigate;
        point.y = Mathf.Max(point.y, spawnPosition.y); // noises from the tunnel are checked from the floor above
        investigatePoint = point;
        stateTimer = 3.5f;
        repathAt = 0f;
    }

    /// <summary>Radio call: every able guard within range checks the position.</summary>
    public static void RadioInvestigate(Vector3 point, float radius, GuardAI caller = null)
    {
        foreach (GuardAI g in All)
            if (g != caller && Vector3.Distance(g.transform.position, caller != null ? caller.transform.position : point) <= radius)
                g.Investigate(point);
    }

    void EnterChase()
    {
        if (State == GuardState.Chase) return;
        State = GuardState.Chase;
        suspicion = 1f;
        chaseTimer = 0f;
        unseenTimer = 0f;
        radioed = false;
        repathAt = 0f;
        if (!alarmRaised && HeistGameManager.Instance != null) HeistGameManager.Instance.RegisterAlert();
        alarmRaised = true;
    }

    /// <summary>Stagger; also interrupts a pending radio call.</summary>
    public void Stun(float seconds)
    {
        if (IsKnockedOut) return;
        State = GuardState.Stunned;
        stateTimer = Mathf.Max(seconds, 0.1f);
        windup = 0f;
        chaseTimer = 0f;
    }

    public void OpenForCounter()
    {
        Stun(1.6f);
        openUntil = Time.time + 1.6f;
    }

    public void ApplyMelee(float damage)
    {
        if (IsKnockedOut) return;
        if (Time.time < openUntil) { KnockOut(); return; } // counter-strike
        health -= damage;
        if (health <= 0f) KnockOut();
        else Stun(0.6f);
    }

    public void OnShot(bool suppressed, Vector3 from)
    {
        if (IsKnockedOut) return;
        bool unaware = State == GuardState.Patrol || State == GuardState.Investigate;
        if (!suppressed || unaware || wounded) { KnockOut(); return; }
        wounded = true;
        lastKnown = from;
        Stun(0.5f);
    }

    public void KnockOut()
    {
        if (IsKnockedOut) return;
        State = GuardState.KnockedOut;
        windup = 0f;
        suspicion = 0f;
        controller.enabled = false;
        cone.SetVisible(false);
        alertPip.SetActive(false);
        ClearMarker();
        // Flat collider-free body: it can still be spotted but blocks nothing.
        rig.SetPose(RigPosture.Down, 0f);
        if (HeistGameManager.Instance != null) HeistGameManager.Instance.RegisterTakedown();
    }

    // ---------- State updates ----------

    void UpdatePatrol()
    {
        ClearMarker();
        if (waypoints == null || waypoints.Length == 0)
        {
            // No route: hold the post and scan left and right.
            if (Flat(transform.position - spawnPosition).magnitude > 0.4f) MoveTo(spawnPosition, PatrolSpeed);
            else Face(spawnRotation * Quaternion.Euler(0f, Mathf.Sin(Time.time * 0.6f) * 45f, 0f) * Vector3.forward);
            return;
        }
        Transform target = waypoints[routeIndex % waypoints.Length];
        if (target == null) { routeIndex++; return; }
        if (pauseTimer > 0f) { pauseTimer -= Time.deltaTime; return; }
        if (MoveTo(target.position, PatrolSpeed))
        {
            routeIndex = (routeIndex + 1) % waypoints.Length;
            pauseTimer = waypointPause;
            repathAt = 0f;
        }
    }

    void UpdateInvestigate()
    {
        if (!MoveTo(investigatePoint, InvestigateSpeed)) return;
        Face(Quaternion.Euler(0f, Mathf.Sin(Time.time * 2f) * 80f, 0f) * transform.forward);
        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f) { State = GuardState.Patrol; alarmRaised = false; repathAt = 0f; }
    }

    void UpdateChase()
    {
        PlayerController p = PlayerController.Instance;
        chaseTimer += Time.deltaTime;
        if (!radioed && chaseTimer > RadioDelay)
        {
            radioed = true;
            SoundRipple.Emit(transform.position, 4f, NoiseKind.Alarm, gameObject);
            RadioInvestigate(lastKnown, RadioRadius, this);
            ShowMarker(lastKnown);
        }
        if (marker != null && unseenTimer <= 0f) marker.transform.position = lastKnown;

        if (unseenTimer > LoseSightTime)
        {
            suspicion = 0.5f;
            State = GuardState.Patrol;
            Investigate(lastKnown);
            return;
        }

        float distance = p != null ? Flat(p.transform.position - transform.position).magnitude : float.MaxValue;
        if (windup > 0f)
        {
            Face(p.transform.position - transform.position);
            windup -= Time.deltaTime;
            if (windup <= 0f) Strike(p);
        }
        else if (distance <= StrikeRange && WorldQuery.HasLineOfSight(Center, p.transform.position + Vector3.up * (p.Height * 0.5f), transform))
        {
            Face(p.transform.position - transform.position);
            if (Time.time >= strikeReadyAt) { windup = StrikeWindup; rig.PlayParry(StrikeWindup); }
        }
        else MoveTo(lastKnown, ChaseSpeed);
    }

    void Strike(PlayerController p)
    {
        windup = 0f;
        strikeReadyAt = Time.time + StrikeRecover;
        rig.PlayAttack(0.25f, 1f);
        Vector3 d = Flat(p.transform.position - transform.position);
        if (d.magnitude > StrikeRange + 0.3f || Vector3.Angle(transform.forward, d) > 70f) return;
        if (p.Weapons.IsParrying) p.Weapons.OnParrySuccess(this);
        else p.TakeHit();
    }

    void UpdateStunned()
    {
        stateTimer -= Time.deltaTime;
        if (stateTimer > 0f) return;
        State = GuardState.Patrol;
        openUntil = 0f;
        // Wake up looking for whoever did it.
        suspicion = 0.6f;
        Investigate(PlayerController.Instance != null ? PlayerController.Instance.transform.position : transform.position);
    }

    // ---------- Movement ----------

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    void Face(Vector3 direction)
    {
        direction = Flat(direction);
        if (direction.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 360f * Time.deltaTime);
    }

    /// <summary>Walks toward the destination; returns true on arrival (or when no progress is possible).</summary>
    bool MoveTo(Vector3 destination, float moveSpeed)
    {
        if (Flat(destination - transform.position).magnitude < 0.5f) return true;

        if (Time.time >= repathAt)
        {
            repathAt = Time.time + 0.5f;
            route.Clear();
            routeStep = 1;
            if (NavMesh.CalculatePath(transform.position, destination, NavMesh.AllAreas, path)) route.AddRange(path.corners);
        }

        Vector3 next = destination;
        if (route.Count > 1)
        {
            while (routeStep < route.Count - 1 && Flat(route[routeStep] - transform.position).magnitude < 0.3f) routeStep++;
            next = route[Mathf.Min(routeStep, route.Count - 1)];
        }

        Vector3 dir = Flat(next - transform.position).normalized;
        Face(dir);
        Vector3 before = transform.position;
        controller.Move((dir * moveSpeed + Vector3.down * 8f) * Time.deltaTime);
        speed = Flat(transform.position - before).magnitude / Time.deltaTime;

        // Give up if pinned against geometry so investigations always end.
        stuckTimer = speed < moveSpeed * 0.2f ? stuckTimer + Time.deltaTime : 0f;
        if (stuckTimer < 1.5f) return false;
        stuckTimer = 0f;
        return true;
    }

    int routeStep;
    float stuckTimer;

    // ---------- Last known position marker ----------

    void ShowMarker(Vector3 position)
    {
        if (marker == null)
        {
            marker = new GameObject("Last Known Position");
            marker.transform.SetParent(VisualKit.TransientRoot, false);
            var ghost = VisualKit.Glow(new Color(0.95f, 0.3f, 0.35f, 0.3f));
            VisualKit.Part(PrimitiveType.Capsule, marker.transform, "Silhouette", new Vector3(0f, 0.75f, 0f), new Vector3(0.45f, 0.65f, 0.3f), ghost);
            VisualKit.Part(PrimitiveType.Sphere, marker.transform, "Head", new Vector3(0f, 1.55f, 0f), Vector3.one * 0.28f, ghost);
        }
        marker.transform.position = position;
    }

    void ClearMarker()
    {
        if (marker != null) Destroy(marker);
        marker = null;
    }

    public void ResetState()
    {
        ClearMarker();
        controller.enabled = false;
        transform.SetPositionAndRotation(spawnPosition, spawnRotation);
        controller.enabled = true;
        State = GuardState.Patrol;
        health = MaxHealth;
        suspicion = stateTimer = pauseTimer = chaseTimer = unseenTimer = windup = strikeReadyAt = openUntil = repathAt = stuckTimer = 0f;
        radioed = wounded = alarmRaised = false;
        BodyDiscovered = false;
        routeIndex = 0;
        route.Clear();
        rig.Snap();
        cone.SetVisible(true);
    }
}
