using UnityEngine;

public enum WeaponSlot { Knife = 1, Baton = 2, Taser = 3, Pistol = 4 }

/// <summary>Weapons 1-4 and the Q decoy bolt.</summary>
[RequireComponent(typeof(PlayerController))]
public class WeaponSystem : MonoBehaviour, IResettable
{
    public const int MagazineSize = 6, StartReserve = 6, MaxTaserCharges = 2, MaxDecoys = 3;

    const float KnifeRange = 1.7f, KnifeArc = 90f, ComboWindow = 0.8f;
    const float BatonRange = 2.2f, BatonArc = 170f, ParryWindow = 0.28f, ParryCooldown = 0.7f;
    const float TaserRange = 7f, TaserStun = 2.6f, TaserRecharge = 12f, TaserNoise = 8f;
    const float PistolRange = 25f, ReloadTime = 1.2f, FireInterval = 0.2f;
    const float SuppressedNoise = 2.6f, UnsuppressedNoise = 11f, GunshotRadioRadius = 18f;
    const float DecoyRange = 10f, DecoyRecharge = 10f;

    PlayerController player;
    float attackReadyAt, comboExpiresAt, parryUntil, parryReadyAt, reloadDoneAt, taserTimer, decoyTimer;
    int combo;

    public WeaponSlot Active { get; private set; } = WeaponSlot.Knife;
    public int Magazine { get; private set; } = MagazineSize;
    public int Reserve { get; private set; } = StartReserve;
    public int TaserCharges { get; private set; } = MaxTaserCharges;
    public int Decoys { get; private set; } = MaxDecoys;
    public bool Suppressed { get; private set; } = true;
    public bool IsReloading => reloadDoneAt > 0f;
    public bool IsParrying => Active == WeaponSlot.Baton && Time.time < parryUntil;

    void Awake()
    {
        player = GetComponent<PlayerController>();
        Registry.Add(this);
    }

    void Start() => Select(Active);

    void OnDestroy() => Registry.Remove(this);

    void Update()
    {
        if (HeistGameManager.IsOver || Time.deltaTime <= 0f) return;
        Recharge();
        FinishReload();

        int slot = GameInput.SlotPressed;
        if (slot != 0) Select((WeaponSlot)slot);

        if (player.IsRolling) return;

        if (GameInput.DecoyPressed) ThrowDecoy();
        if (GameInput.SuppressorPressed && Active == WeaponSlot.Pistol)
        {
            Suppressed = !Suppressed;
            player.Rig.SetSuppressor(Suppressed);
        }
        if (GameInput.ReloadPressed && Active == WeaponSlot.Pistol) StartReload();
        if (GameInput.ParryPressed && Active == WeaponSlot.Baton) Parry();
        if (GameInput.AttackPressed && Time.time >= attackReadyAt) Attack();
    }

    void Select(WeaponSlot slot)
    {
        Active = slot;
        combo = 0;
        reloadDoneAt = 0f; // swapping cancels a reload
        parryUntil = 0f;
        player.Rig.SetWeapon((int)slot);
        player.Rig.SetSuppressor(Suppressed);
    }

    /// <summary>Horizontal direction from the operator to the cursor.</summary>
    Vector3 AimDirection()
    {
        if (GameInput.TryAimPoint(player.ViewCamera, transform.position.y + 1f, out Vector3 point))
        {
            Vector3 d = point - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) return d.normalized;
        }
        return transform.forward;
    }

    Vector3 Chest => transform.position + Vector3.up * (player.Height * 0.65f);

    void Attack()
    {
        Vector3 aim = AimDirection();
        player.FaceTowards(aim, 0.35f);
        switch (Active)
        {
            case WeaponSlot.Knife: KnifeSlash(aim); break;
            case WeaponSlot.Baton: BatonSweep(aim); break;
            case WeaponSlot.Taser: FireTaser(aim); break;
            case WeaponSlot.Pistol: FirePistol(aim); break;
        }
    }

    void KnifeSlash(Vector3 aim)
    {
        combo = Time.time < comboExpiresAt ? combo % 3 + 1 : 1;
        comboExpiresAt = Time.time + ComboWindow;
        bool finisher = combo == 3;
        attackReadyAt = Time.time + (finisher ? 0.5f : 0.25f);
        player.Rig.PlayAttack(0.22f, combo == 2 ? -1f : 1f);
        GameAudio.Play(Sfx.KnifeSlash, transform.position, finisher ? 1f : 0.7f);
        Sweep(aim, KnifeRange, KnifeArc, finisher ? 1.5f : 0.75f, false);
    }

    void BatonSweep(Vector3 aim)
    {
        attackReadyAt = Time.time + 0.6f;
        player.Rig.PlayAttack(0.34f, 1f);
        GameAudio.Play(Sfx.BatonSwing, transform.position, 0.8f);
        Sweep(aim, BatonRange, BatonArc, 1.5f, true);
    }

    void Sweep(Vector3 aim, float range, float arc, float damage, bool multi)
    {
        bool hit = false;
        for (int i = GuardAI.All.Count - 1; i >= 0; i--)
        {
            GuardAI guard = GuardAI.All[i];
            if (!InArc(guard, aim, range, arc)) continue;
            guard.ApplyMelee(damage);
            hit = true;
            if (!multi) break;
        }
        if (!hit) return;
        SoundRipple.Emit(transform.position, 2f, NoiseKind.Melee, gameObject);
        Impact(0.08f, 0.05f);
    }

    bool InArc(GuardAI guard, Vector3 aim, float range, float arc)
    {
        if (guard.IsKnockedOut) return false;
        Vector3 d = guard.transform.position - transform.position;
        d.y = 0f;
        return d.magnitude <= range
            && Vector3.Angle(aim, d) <= arc * 0.5f
            && WorldQuery.HasLineOfSight(Chest, guard.Center);
    }

    void Parry()
    {
        if (Time.time < parryReadyAt) return;
        parryUntil = Time.time + ParryWindow;
        parryReadyAt = Time.time + ParryCooldown;
        player.FaceTowards(AimDirection(), 0.3f);
        player.Rig.PlayParry(ParryWindow);
        GameAudio.Play(Sfx.BatonSwing, transform.position, 0.4f);
    }

    /// <summary>Called when a parry catches a guard strike.</summary>
    public void OnParrySuccess(GuardAI guard)
    {
        parryUntil = 0f;
        attackReadyAt = 0f; // counter immediately
        GameAudio.Play(Sfx.BatonParry, transform.position);
        SoundRipple.Emit(transform.position, 2f, NoiseKind.Melee, gameObject);
        Impact(0.12f, 0.08f);
        guard.OpenForCounter();
    }

    /// <summary>E with the knife: silent knockout from behind an unaware or investigating guard.</summary>
    public bool TryTakedown()
    {
        GuardAI guard = TakedownTarget();
        if (guard == null) return false;
        player.FaceTowards(guard.transform.position - transform.position, 0.4f);
        player.Rig.PlayAttack(0.3f, 1f);
        GameAudio.Play(Sfx.KnifeSlash, transform.position, 0.35f);
        guard.KnockOut();
        Impact(0.1f, 0.09f);
        return true;
    }

    public GuardAI TakedownTarget()
    {
        if (Active != WeaponSlot.Knife) return null;
        foreach (GuardAI guard in GuardAI.All)
        {
            if (!guard.CanBeTakenDown) continue;
            Vector3 d = transform.position - guard.transform.position;
            d.y = 0f;
            if (d.magnitude <= 1.6f && Vector3.Angle(-guard.transform.forward, d) <= 65f && WorldQuery.HasLineOfSight(Chest, guard.Center))
                return guard;
        }
        return null;
    }

    void FireTaser(Vector3 aim)
    {
        if (TaserCharges <= 0) return;
        TaserCharges--;
        GameAudio.Play(Sfx.TaserSnap, transform.position);
        attackReadyAt = Time.time + 0.7f;

        // Forgiving cone: closest guard within a few degrees of the aim.
        GuardAI target = null;
        float best = TaserRange;
        foreach (GuardAI guard in GuardAI.All)
        {
            if (!InArc(guard, aim, TaserRange, 24f)) continue;
            float dist = Vector3.Distance(transform.position, guard.transform.position);
            if (dist <= best) { best = dist; target = guard; }
        }

        Vector3 muzzle = player.Rig.MuzzlePosition;
        Vector3 end = target != null ? target.Center
            : muzzle + aim * WorldQuery.WallDistance(muzzle, aim, TaserRange, transform);
        CombatFx.Tracer(muzzle, end, new Color(0.45f, 0.8f, 1f, 1f), 0.12f);
        if (target != null) target.Stun(TaserStun);
        SoundRipple.Emit(transform.position, TaserNoise, NoiseKind.Taser, gameObject);
        Impact(0.07f, target != null ? 0.05f : 0f);
    }

    void FirePistol(Vector3 aim)
    {
        if (IsReloading) return;
        if (Magazine <= 0) { StartReload(); return; }
        Magazine--;
        attackReadyAt = Time.time + FireInterval;

        Vector3 origin = Chest;
        Vector3 direction = aim;
        // Pointing the cursor at a target (e.g. a high camera) aims straight at it.
        Camera cam = player.ViewCamera;
        if (cam != null && WorldQuery.FirstHit(cam.transform.position, cam.ScreenPointToRay(GameInput.PointerPosition).direction, 60f, transform, out RaycastHit under)
            && under.collider.GetComponentInParent<IShootable>() != null)
            direction = (under.collider.bounds.center - origin).normalized;

        Vector3 end = origin + direction * PistolRange;
        if (WorldQuery.FirstHit(origin, direction, PistolRange, transform, out RaycastHit hit))
        {
            end = hit.point;
            hit.collider.GetComponentInParent<IShootable>()?.OnShot(Suppressed, transform.position);
        }

        Vector3 muzzle = player.Rig.MuzzlePosition;
        CombatFx.MuzzleFlash(muzzle, Suppressed ? 1.2f : 6f);
        CombatFx.Tracer(muzzle, end, new Color(1f, 0.85f, 0.55f, 0.9f));
        CombatFx.ShellEject(muzzle - direction * 0.15f, transform.right);
        GameAudio.Play(Suppressed ? Sfx.PistolSuppressed : Sfx.PistolUnsuppressed, muzzle);
        SoundRipple.Emit(transform.position, Suppressed ? SuppressedNoise : UnsuppressedNoise, NoiseKind.Gunshot, gameObject);
        if (!Suppressed)
        {
            GuardAI.RadioInvestigate(transform.position, GunshotRadioRadius);
            if (HeistGameManager.Instance != null) HeistGameManager.Instance.RegisterLoudShot();
        }
        if (TacticalCamera.Instance != null) TacticalCamera.Instance.Shake(Suppressed ? 0.05f : 0.12f);
    }

    void StartReload()
    {
        if (IsReloading || Magazine >= MagazineSize || Reserve <= 0) return;
        reloadDoneAt = Time.time + ReloadTime;
        GameAudio.Play(Sfx.Reload, transform.position, 0.8f);
    }

    void FinishReload()
    {
        if (!IsReloading || Time.time < reloadDoneAt) return;
        int loaded = Mathf.Min(MagazineSize - Magazine, Reserve);
        Magazine += loaded;
        Reserve -= loaded;
        reloadDoneAt = 0f;
    }

    void ThrowDecoy()
    {
        if (Decoys <= 0) return;
        float floor = transform.position.y + 0.08f;
        if (!GameInput.TryAimPoint(player.ViewCamera, floor, out Vector3 target))
            target = transform.position + transform.forward * 5f;
        Vector3 offset = Vector3.ClampMagnitude(new Vector3(target.x - transform.position.x, 0f, target.z - transform.position.z), DecoyRange);
        Decoys--;
        player.FaceTowards(offset, 0.3f);
        DecoyBolt.Throw(Chest, new Vector3(transform.position.x, floor, transform.position.z) + offset);
    }

    void Recharge()
    {
        if (TaserCharges < MaxTaserCharges && (taserTimer += Time.deltaTime) >= TaserRecharge) { TaserCharges++; taserTimer = 0f; }
        if (Decoys < MaxDecoys && (decoyTimer += Time.deltaTime) >= DecoyRecharge) { Decoys++; decoyTimer = 0f; }
    }

    static void Impact(float shake, float hitStop)
    {
        if (TacticalCamera.Instance == null) return;
        TacticalCamera.Instance.Shake(shake);
        if (hitStop > 0f) TacticalCamera.Instance.HitStop(hitStop);
    }

    public void ResetState()
    {
        Magazine = MagazineSize;
        Reserve = StartReserve;
        TaserCharges = MaxTaserCharges;
        Decoys = MaxDecoys;
        Suppressed = true;
        attackReadyAt = comboExpiresAt = parryReadyAt = taserTimer = decoyTimer = 0f;
        Select(WeaponSlot.Knife);
    }
}
