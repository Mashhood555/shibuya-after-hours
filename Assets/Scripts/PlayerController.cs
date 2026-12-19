using UnityEngine;

public enum PlayerState { Standing, Sprinting, Crouching, CrouchSprinting, Prone, Dodging, Rolling }

/// <summary>
/// Camera-relative WASD locomotion, posture, jump, dodge/roll, health and E-interaction.
/// The transform position is the operator's feet.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour, IResettable
{
    public static PlayerController Instance { get; private set; }

    const float Radius = 0.3f, StandHeight = 1.8f, CrouchHeight = 1.2f, ProneHeight = 0.6f, RollHeight = 1f;
    const float RollDuration = 0.42f, InvulnerableTime = 0.28f, RollSpeed = 8.4f, RollCooldown = 0.55f, RollNoise = 2.2f;
    // Jump: lighter gravity around the apex, heavier on the way down. Peaks near 0.7 m, too low to mount the display cases.
    const float JumpSpeed = 4.4f, RiseGravity = 16f, ApexGravity = 10f, FallGravity = 21f, ApexSpeed = 1.2f;
    const float JumpHeadroom = 0.35f, JumpNoise = 2f, GroundStick = -8f;
    public const int MaxHealth = 3;

    [SerializeField] Camera viewCamera;
    [SerializeField] WeaponSystem weapons;

    [Header("Operator body")]
    [SerializeField] GameObject operatorModel;
    [SerializeField] RuntimeAnimatorController operatorAnimator;

    CharacterController controller;
    OperatorRig rig;

    enum Posture { Stand, Crouch, Prone }
    Posture posture;

    Vector3 rollDirection, spawnPosition;
    Quaternion spawnRotation;
    float rollTime = -1f, rollReadyAt, stepTimer, holdTime, verticalSpeed, airPeak;
    IInteractable focused;

    public PlayerState State { get; private set; }
    public int Health { get; private set; } = MaxHealth;
    public Vector3 PlanarVelocity { get; private set; }
    public bool IsRolling => rollTime >= 0f;
    public bool IsInvulnerable => IsRolling && rollTime < InvulnerableTime;
    public bool IsProne => State == PlayerState.Prone;
    public bool IsAirborne { get; private set; }
    public float Height => controller.height;
    public float BodyRadius => Radius;
    public OperatorRig Rig => rig;
    public Camera ViewCamera => viewCamera != null ? viewCamera : Camera.main;
    public WeaponSystem Weapons => weapons;
    public string Prompt => focused != null ? focused.Prompt : null;
    public float HoldProgress => focused != null && focused.HoldTime > 0f ? Mathf.Clamp01(holdTime / focused.HoldTime) : 0f;

    /// <summary>Camera height above the feet for the current state, never above the smoothed capsule top.</summary>
    public float EyeHeight
    {
        get
        {
            float eye;
            switch (State)
            {
                case PlayerState.Crouching: eye = 1.08f; break;
                case PlayerState.CrouchSprinting: eye = 1.00f; break;
                case PlayerState.Prone: eye = 0.42f; break;
                case PlayerState.Dodging:
                case PlayerState.Rolling: eye = 0.55f; break;
                default: eye = 1.68f; break;
            }
            return Mathf.Min(eye, controller.height - 0.08f);
        }
    }

    /// <summary>0..1 through the current roll, or -1.</summary>
    public float RollProgress => IsRolling ? Mathf.Clamp01(rollTime / RollDuration) : -1f;
    public Vector3 RollDirection => rollDirection;
    /// <summary>1 when a roll is ready; fills from 0 after each roll.</summary>
    public float RollReady => 1f - Mathf.Clamp01((rollReadyAt - Time.time) / RollCooldown);
    /// <summary>Radius of the footstep noise at the current pace.</summary>
    public float Noise { get; private set; }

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
        rig.Build(operatorModel, operatorAnimator);

        if (weapons == null) weapons = GetComponent<WeaponSystem>();
        if (weapons == null) weapons = gameObject.AddComponent<WeaponSystem>();

        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
        Registry.Add(this);
    }

    void OnDestroy()
    {
        Registry.Remove(this);
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (HeistGameManager.IsOver || Time.deltaTime <= 0f || ServiceElevator.InTransit)
        {
            PlanarVelocity = Vector3.zero;
            return;
        }

        Vector3 move = CameraRelative(GameInput.Move);
        if (!IsRolling && !IsAirborne)
        {
            HandlePostureInput();
            if (GameInput.RollPressed && move.sqrMagnitude > 0.01f && Time.time >= rollReadyAt) StartRoll(move.normalized);
            else if (GameInput.JumpPressed) TryJump();
        }

        if (IsRolling) UpdateRoll();
        else UpdateLocomotion(move);

        UpdateCapsule();
        UpdateFacing();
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
        Noise = moving && !IsAirborne ? noise : 0f;

        stepTimer -= Time.deltaTime;
        if (moving && !IsAirborne && stepTimer <= 0f)
        {
            SoundRipple.Emit(transform.position, noise, NoiseKind.Footstep, gameObject);
            if (posture == Posture.Stand) GameAudio.Play(Sfx.Footstep, transform.position, sprint ? 0.9f : 0.55f);
            else GameAudio.Play(Sfx.CrouchRustle, transform.position, posture == Posture.Prone ? 0.25f : 0.45f);
            stepTimer = sprint ? 0.3f : 0.5f;
        }
    }

    /// <summary>Grounded jump. Not from prone, and not where there is no room to rise.</summary>
    void TryJump()
    {
        if (posture == Posture.Prone || !controller.isGrounded || !Fits(StandHeight + JumpHeadroom)) return;
        posture = Posture.Stand;
        IsAirborne = true;
        verticalSpeed = JumpSpeed;
        airPeak = transform.position.y;
        SoundRipple.Emit(transform.position, JumpNoise, NoiseKind.Footstep, gameObject);
        GameAudio.Play(Sfx.CrouchRustle, transform.position, 0.6f);
    }

    void Move(Vector3 planar)
    {
        float dt = Time.deltaTime;
        float vertical = GroundStick; // hugs stairs and ramps while walking
        if (IsAirborne)
        {
            float gravity = Mathf.Abs(verticalSpeed) < ApexSpeed ? ApexGravity : verticalSpeed > 0f ? RiseGravity : FallGravity;
            float next = verticalSpeed - gravity * dt;
            vertical = (verticalSpeed + next) * 0.5f;
            verticalSpeed = next;
        }

        Vector3 before = transform.position;
        CollisionFlags flags = controller.Move((planar + Vector3.up * vertical) * dt);
        Vector3 delta = transform.position - before;
        delta.y = 0f;
        PlanarVelocity = delta / dt;

        if (!IsAirborne) return;
        airPeak = Mathf.Max(airPeak, transform.position.y);
        if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
        if ((flags & CollisionFlags.Below) != 0 && verticalSpeed <= 0f) Land();
    }

    void Land()
    {
        IsAirborne = false;
        verticalSpeed = 0f;
        stepTimer = 0.3f;
        GameAudio.Play(Sfx.Footstep, transform.position, 0.6f);
        if (TacticalCamera.Instance != null)
            TacticalCamera.Instance.LandDip(Mathf.Clamp01(0.4f + (airPeak - transform.position.y)));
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

    void UpdateFacing()
    {
        // The body follows the view so takedowns, parries and throws face where you look.
        if (TacticalCamera.Instance != null)
            transform.rotation = Quaternion.Euler(0f, TacticalCamera.Instance.Yaw, 0f);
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
            if (Mathf.Abs(d.y) > 2.2f) continue; // nothing is used through a floor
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
        IsAirborne = false;
        verticalSpeed = 0f;
        controller.enabled = false;
        transform.position = position;
        controller.enabled = true;
    }

    public void ResetState()
    {
        Teleport(spawnPosition);
        transform.rotation = spawnRotation;
        posture = Posture.Stand;
        State = PlayerState.Standing;
        Health = MaxHealth;
        PlanarVelocity = Vector3.zero;
        rollTime = -1f;
        rollReadyAt = stepTimer = holdTime = 0f;
        focused = null;
        SetCapsule(StandHeight);
        rig.Snap();
    }
}
