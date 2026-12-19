using UnityEngine;

/// <summary>
/// The thrown carbon knife: spins along its path with a metallic trail, sparks and rings on impact,
/// sticks into walls and floors (or staggers a guard), then returns by itself or with E.
/// </summary>
public class ThrownKnife : MonoBehaviour, IInteractable
{
    const float Speed = 21f, Gravity = 6f, MaxFlight = 1.6f, StuckTime = 6f, ReturnSpeed = 18f;
    const float ImpactNoise = 4.5f, Damage = 1f;

    enum Phase { Flying, Stuck, Returning }

    Phase phase;
    Vector3 velocity;
    float timer;
    WeaponSystem owner;
    Transform model;
    TrailRenderer trail;

    public bool IsStuck => phase == Phase.Stuck;
    public string Prompt => "[E] Recover the knife";
    public Vector3 Position => transform.position;
    public float Range => 1.8f;
    public float HoldTime => 0f;
    public bool CanInteract => phase == Phase.Stuck;

    public static ThrownKnife Throw(WeaponSystem owner, Vector3 from, Vector3 direction)
    {
        var go = new GameObject("Thrown Knife");
        go.transform.SetParent(VisualKit.TransientRoot, false);
        go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(direction));
        var knife = go.AddComponent<ThrownKnife>();
        knife.owner = owner;
        knife.velocity = direction * Speed;
        knife.model = WeaponModels.Knife(go.transform);
        knife.model.localScale = Vector3.one * 1.25f;

        knife.trail = go.AddComponent<TrailRenderer>();
        knife.trail.sharedMaterial = VisualKit.Glow(Color.white);
        knife.trail.time = 0.16f;
        knife.trail.startWidth = 0.07f;
        knife.trail.endWidth = 0f;
        knife.trail.minVertexDistance = 0.05f;
        knife.trail.startColor = new Color(0.85f, 0.93f, 1f, 0.85f);
        knife.trail.endColor = new Color(0.5f, 0.7f, 0.9f, 0f);
        Registry.Add(knife);
        return knife;
    }

    void OnDestroy()
    {
        Registry.Remove(this);
        if (trail != null) Destroy(trail.sharedMaterial);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || HeistGameManager.IsOver) return;
        timer += dt;
        switch (phase)
        {
            case Phase.Flying: Fly(dt); break;
            case Phase.Stuck: if (timer >= StuckTime) Recall(); break;
            case Phase.Returning: Return(dt); break;
        }
    }

    void Fly(float dt)
    {
        velocity += Vector3.down * Gravity * dt;
        Vector3 step = velocity * dt;
        float len = step.magnitude;
        if (len > 0f && WorldQuery.FirstHit(transform.position, step / len, len + 0.1f, owner.transform, out RaycastHit hit))
        {
            Impact(hit, step / len);
            return;
        }
        transform.position += step;
        transform.rotation = Quaternion.LookRotation(velocity);
        model.Rotate(1800f * dt, 0f, 0f, Space.Self);
        if (timer >= MaxFlight) Recall();
    }

    void Impact(RaycastHit hit, Vector3 direction)
    {
        CombatFx.Sparks(hit.point, hit.normal, 16);
        model.localRotation = Quaternion.identity;

        GuardAI guard = hit.collider.GetComponentInParent<GuardAI>();
        if (guard != null)
        {
            // A blade in a guard staggers (or drops an already wounded one), then comes straight back.
            guard.ApplyMelee(Damage);
            SoundRipple.Emit(hit.point, 2.5f, NoiseKind.Melee, owner.gameObject);
            if (TacticalCamera.Instance != null) { TacticalCamera.Instance.Shake(0.07f); TacticalCamera.Instance.HitStop(0.07f); }
            transform.position = hit.point;
            Recall();
            return;
        }

        hit.collider.GetComponentInParent<IShootable>()?.OnShot(true, owner.transform.position);
        // Bury the point a few centimetres; the grip stays proud of the surface.
        transform.rotation = Quaternion.LookRotation(direction);
        transform.position = hit.point - direction * 0.36f;
        phase = Phase.Stuck;
        timer = 0f;
        trail.emitting = false;
        SoundRipple.Emit(hit.point, ImpactNoise, NoiseKind.Decoy, owner.gameObject);
        if (TacticalCamera.Instance != null) TacticalCamera.Instance.Shake(0.03f);
    }

    void Recall()
    {
        phase = Phase.Returning;
        timer = 0f;
        if (trail != null) trail.emitting = true;
    }

    void Return(float dt)
    {
        Vector3 target = owner.transform.position + Vector3.up * 1f;
        transform.position = Vector3.MoveTowards(transform.position, target, ReturnSpeed * dt);
        model.Rotate(-1500f * dt, 0f, 0f, Space.Self);
        if ((transform.position - target).sqrMagnitude < 0.2f) Collect();
    }

    public void Interact() => Collect();

    void Collect()
    {
        owner.OnKnifeRecovered();
        Destroy(gameObject);
    }
}
