using UnityEngine;

public enum PlayerState { Standing, Sprinting, Crouching, CrouchSprinting, Prone, Dodging, Rolling }

/// <summary>
/// Camera-relative WASD locomotion, posture, dodge/roll, health and E-interaction.
/// The transform position is the operator's feet.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour, IResettable
{
    public static PlayerController Instance { get; private set; }

    const float Radius = 0.3f, StandHeight = 1.8f, CrouchHeight = 1.2f, ProneHeight = 0.6f, RollHeight = 1f;
    const float RollDuration = 0.42f, InvulnerableTime = 0.28f, RollSpeed = 8.4f, RollCooldown = 0.55f, RollNoise = 2.2f;
    public const int MaxHealth = 3;

    [SerializeField] Camera viewCamera;
    [SerializeField] WeaponSystem weapons;

    CharacterController controller;
    OperatorRig rig;

    enum Posture { Stand, Crouch, Prone }
    Posture posture;

    Vector3 rollDirection, spawnPosition, faceDirection;
    Quaternion spawnRotation;
    float rollTime = -1f, rollReadyAt, stepTimer, faceTimer, holdTime;
    IInteractable focused;

    public PlayerState State { get; private set; }
    public int Health { get; private set; } = MaxHealth;
    public Vector3 PlanarVelocity { get; private set; }
    public bool IsRolling => rollTime >= 0f;
    public bool IsInvulnerable => IsRolling && rollTime < InvulnerableTime;
    public bool IsProne => State == PlayerState.Prone;
    public float Height => controller.height;
    public float BodyRadius => Radius;
    public OperatorRig Rig => rig;
    public Camera ViewCamera => viewCamera != null ? viewCamera : Camera.main;
    public WeaponSystem Weapons => weapons;
    public string Prompt => focused != null ? focused.Prompt : null;
    public float HoldProgress => focused != null && focused.HoldTime > 0f ? Mathf.Clamp01(holdTime / focused.HoldTime) : 0f;

    /// <summary>Camera height above the feet; follows the smoothed capsule (1.62 / 1.02 / 0.42 / rolling).</summary>
    public float EyeHeight => controller.height - 0.18f;

    /// <summary>Tucked into a shadow alcove without sprinting or rolling.</summary>
    public bool InShadow => !IsRolling && State != PlayerState.Sprinting && State != PlayerState.CrouchSprinting
        && ShadowAlcove.Contains(transform.position);

    /// <summary>In shadow and no conscious guard close enough to make you out.</summary>
    public bool IsHidden
    {
        get
        {
            if (!InShadow) return false;
            foreach (GuardAI g in GuardAI.All)
                if (!g.IsKnockedOut && (g.transform.position - transform.position).sqrMagnitude < 2.2f * 2.2f) return false;
            return true;
        }
    }

    /// <summary>Multiplier on enemy sight range and detection speed.</summary>
    public float Visibility
    {
        get
        {
            float posed;
            switch (State)
            {
                case PlayerState.Crouching: posed = 0.55f; break;
                case PlayerState.CrouchSprinting: posed = 0.75f; break;
                case PlayerState.Prone: posed = 0.25f; break;
                default: posed = 1f; break;
            }
            // 0.15 of a 10 m sight range: a guard has to be almost on top of you.
            return InShadow ? Mathf.Min(posed, 0.15f) : posed;
        }
    }

    void Awake()
    {
        Instance = this;
        controller = GetComponent<CharacterController>();
        controller.radius = Radius;
        controller.skinWidth = 0.03f;
        controller.stepOffset = 0.2f;
        SetCapsule(StandHeight);

        rig = new GameObject("Operator Rig").AddComponent<OperatorRig>();
        rig.transform.SetParent(transform, false);
        rig.Build(true, new Color(0.14f, 0.15f, 0.17f));

        if (weapons == null) weapons = GetComponent<WeaponSystem>();
        if (weapons == null) weapons = gameObject.AddComponent<WeaponSystem>();

        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
        faceDirection = transform.forward;
        Registry.Add(this);
    }

    void OnDestroy()
    {
        Registry.Remove(this);
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (HeistGameManager.IsOver || Time.deltaTime <= 0f)
        {
            PlanarVelocity = Vector3.zero;
            return;
        }

        Vector3 move = CameraRelative(GameInput.Move);
        if (!IsRolling)
        {
            HandlePostureInput();
            if (GameInput.RollPressed && move.sqrMagnitude > 0.01f && Time.time >= rollReadyAt) StartRoll(move.normalized);
        }

        if (IsRolling) UpdateRoll();
        else UpdateLocomotion(move);

        UpdateCapsule();
        UpdateFacing(move);
        UpdateInteraction();

        rig.SetRoll(IsRolling ? Mathf.Clamp01(rollTime / RollDuration) : -1f, State == PlayerState.Dodging);
        rig.SetPose(posture == Posture.Prone ? RigPosture.Prone : posture == Posture.Crouch ? RigPosture.Crouch : RigPosture.Stand,
            PlanarVelocity.magnitude);
    }

    /// <summary>Input mapped onto the camera's flattened forward/right.</summary>
    Vector3 CameraRelative(Vector2 input)
    {
        Camera cam = ViewCamera;
        if (cam == null) return new Vector3(input.x, 0f, input.y);
        Vector3 fwd = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized;
        return Vector3.ClampMagnitude(fwd * input.y + right * input.x, 1f);
    }

    bool Fits(float height) => WorldQuery.CapsuleFits(transform.position, height, Radius);

    void HandlePostureInput()
    {
        if (GameInput.CrouchPressed)
        {
            if (posture == Posture.Crouch) { if (Fits(StandHeight)) posture = Posture.Stand; }
            else if (posture == Posture.Stand || Fits(CrouchHeight)) posture = Posture.Crouch;
        }
        if (GameInput.PronePressed)
        {
            if (posture != Posture.Prone) posture = Posture.Prone;
            else if (Fits(StandHeight)) posture = Posture.Stand;
            else if (Fits(CrouchHeight)) posture = Posture.Crouch;
        }
    }

    void UpdateLocomotion(Vector3 move)
    {
        bool moving = move.sqrMagnitude > 0.01f;
        bool sprint = GameInput.Sprint && moving;
        float speed, noise;

        switch (posture)
        {
            case Posture.Crouch:
                State = sprint ? PlayerState.CrouchSprinting : PlayerState.Crouching;
                speed = sprint ? 4.2f : 2.6f;
                noise = sprint ? 2.8f : 1f;
                break;
            case Posture.Prone:
                State = PlayerState.Prone;
                speed = 1.35f;
                noise = 0.35f;
                break;
            default:
                State = sprint ? PlayerState.Sprinting : PlayerState.Standing;
                speed = sprint ? 6.8f : 4.6f;
                noise = sprint ? 7.5f : 3f;
                break;
        }

        Move(move * speed);

        stepTimer -= Time.deltaTime;
        if (moving && stepTimer <= 0f)
        {
            SoundRipple.Emit(transform.position, noise, NoiseKind.Footstep, gameObject);
            if (posture == Posture.Stand) GameAudio.Play(Sfx.Footstep, transform.position, sprint ? 0.9f : 0.55f);
            else GameAudio.Play(Sfx.CrouchRustle, transform.position, posture == Posture.Prone ? 0.25f : 0.45f);
            stepTimer = sprint ? 0.3f : 0.5f;
        }
    }

    void Move(Vector3 planar)
    {
        Vector3 before = transform.position;
        controller.Move((planar + Vector3.down * 8f) * Time.deltaTime);
        Vector3 delta = transform.position - before;
        delta.y = 0f;
        PlanarVelocity = delta / Time.deltaTime;
    }

    void StartRoll(Vector3 direction)
    {
        rollDirection = direction;
        rollTime = 0f;
        State = Vector3.Dot(direction, transform.forward) < -0.3f ? PlayerState.Dodging : PlayerState.Rolling;
        rollReadyAt = Time.time + RollCooldown;
        SoundRipple.Emit(transform.position, RollNoise, NoiseKind.Roll, gameObject);
        GameAudio.Play(Sfx.Roll, transform.position, 0.8f);
        if (TacticalCamera.Instance != null) TacticalCamera.Instance.Shake(0.05f);
    }

    void UpdateRoll()
    {
        rollTime += Time.deltaTime;
        Move(rollDirection * RollSpeed);
        if (rollTime < RollDuration) return;

        rollTime = -1f;
        // Never pop up into low cover: fall back to the tallest posture that fits.
        if (posture == Posture.Prone) posture = Posture.Crouch;
        if (posture == Posture.Stand && !Fits(StandHeight)) posture = Posture.Crouch;
        if (posture == Posture.Crouch && !Fits(CrouchHeight)) posture = Posture.Prone;
        State = posture == Posture.Stand ? PlayerState.Standing : posture == Posture.Crouch ? PlayerState.Crouching : PlayerState.Prone;
    }

    void UpdateCapsule()
    {
        float target = posture == Posture.Stand ? StandHeight : posture == Posture.Crouch ? CrouchHeight : ProneHeight;
        if (IsRolling) target = Fits(RollHeight) ? Mathf.Min(RollHeight, target) : ProneHeight;

        float next = Mathf.MoveTowards(controller.height, target, 6f * Time.deltaTime);
        if (next > controller.height && !Fits(next)) return;
        SetCapsule(next);
    }

    void SetCapsule(float height)
    {
        controller.height = height;
        controller.center = new Vector3(0f, height * 0.5f + controller.skinWidth, 0f);
    }

    /// <summary>Turn toward an attack or aim direction for a short time.</summary>
    public void FaceTowards(Vector3 direction, float duration)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;
        faceDirection = direction.normalized;
        faceTimer = duration;
        transform.rotation = Quaternion.LookRotation(faceDirection);
    }

    void UpdateFacing(Vector3 move)
    {
        faceTimer -= Time.deltaTime;
        if (TacticalCamera.IsFirstPerson)
        {
            // The body follows the view so takedowns, parries and throws face where you look.
            faceDirection = Quaternion.Euler(0f, TacticalCamera.Instance.Yaw, 0f) * Vector3.forward;
            transform.rotation = Quaternion.LookRotation(faceDirection);
            return;
        }
        if (IsRolling) faceDirection = State == PlayerState.Dodging ? -rollDirection : rollDirection;
        else if (faceTimer <= 0f && move.sqrMagnitude > 0.01f) faceDirection = move.normalized;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(faceDirection), 1f - Mathf.Exp(-18f * Time.deltaTime));
    }

    // E goes to a knife takedown first, otherwise to the nearest usable object.
    void UpdateInteraction()
    {
        if (GameInput.InteractPressed && !IsRolling && weapons.TryTakedown()) { focused = null; holdTime = 0f; return; }

        IInteractable nearest = null;
        float best = float.MaxValue;
        foreach (var item in Registry.Interactables)
        {
            if (!item.CanInteract) continue;
            Vector3 d = item.Position - transform.position;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist <= item.Range && dist < best) { best = dist; nearest = item; }
        }
        if (nearest != focused) holdTime = 0f;
        focused = nearest;
        if (focused == null || IsRolling) return;

        if (focused.HoldTime <= 0f)
        {
            if (GameInput.InteractPressed) focused.Interact();
        }
        else if (GameInput.InteractHeld)
        {
            holdTime += Time.deltaTime;
            if (holdTime >= focused.HoldTime) { focused.Interact(); holdTime = 0f; focused = null; }
        }
        else holdTime = 0f;
    }

    /// <summary>A guard strike. Ignored during roll invulnerability frames.</summary>
    public void TakeHit()
    {
        if (IsInvulnerable || HeistGameManager.IsOver) return;
        Health--;
        if (TacticalCamera.Instance != null) TacticalCamera.Instance.Shake(0.2f);
        if (Health <= 0 && HeistGameManager.Instance != null) HeistGameManager.Instance.Fail();
    }

    /// <summary>Moves the operator, bypassing CharacterController position caching.</summary>
    public void Teleport(Vector3 position)
    {
        controller.enabled = false;
        transform.position = position;
        controller.enabled = true;
    }

    public void ResetState()
    {
        Teleport(spawnPosition);
        transform.rotation = spawnRotation;
        faceDirection = spawnRotation * Vector3.forward;
        posture = Posture.Stand;
        State = PlayerState.Standing;
        Health = MaxHealth;
        PlanarVelocity = Vector3.zero;
        rollTime = -1f;
        rollReadyAt = stepTimer = faceTimer = holdTime = 0f;
        focused = null;
        SetCapsule(StandHeight);
        rig.Snap();
    }
}
