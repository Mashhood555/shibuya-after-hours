using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The only place input is read. Uses the new Input System exclusively.
/// Movement is bound to W/A/S/D only; Arrow keys are deliberately unbound.
/// </summary>
public static class GameInput
{
    static Keyboard K => Keyboard.current;
    static Mouse M => Mouse.current;

    static bool Down(UnityEngine.InputSystem.Controls.ButtonControl b) => b != null && b.wasPressedThisFrame;

    /// <summary>Raw WASD axis, x = strafe, y = forward, length clamped to 1.</summary>
    public static Vector2 Move
    {
        get
        {
            if (K == null) return Vector2.zero;
            var v = new Vector2(
                (K.dKey.isPressed ? 1f : 0f) - (K.aKey.isPressed ? 1f : 0f),
                (K.wKey.isPressed ? 1f : 0f) - (K.sKey.isPressed ? 1f : 0f));
            return Vector2.ClampMagnitude(v, 1f);
        }
    }

    public static bool Sprint => K != null && K.shiftKey.isPressed;
    public static bool CrouchPressed => Down(K?.cKey);
    public static bool PronePressed => Down(K?.zKey);
    public static bool RollPressed => Down(K?.spaceKey);
    public static bool InteractPressed => Down(K?.eKey);
    public static bool InteractHeld => K != null && K.eKey.isPressed;
    public static bool ReloadPressed => Down(K?.rKey);
    public static bool SuppressorPressed => Down(K?.vKey);
    public static bool DecoyPressed => Down(K?.qKey);
    public static bool RetryPressed => Down(K?.rKey) || Down(K?.enterKey);
    public static bool AttackPressed => Down(M?.leftButton);
    public static bool ParryPressed => Down(M?.rightButton);
    public static bool ViewTogglePressed => Down(K?.tabKey);

    /// <summary>Raw mouse movement this frame in pixels (first-person look).</summary>
    public static Vector2 LookDelta => M != null ? M.delta.ReadValue() : Vector2.zero;

    /// <summary>Set by the camera in first person: aiming then comes from this screen point, not the cursor.</summary>
    public static Vector2? CrosshairOverride { get; set; }

    public static Vector2 PointerPosition => CrosshairOverride ?? (M != null ? M.position.ReadValue() : Vector2.zero);

    /// <summary>Weapon slot 1-4 pressed this frame, or 0.</summary>
    public static int SlotPressed
    {
        get
        {
            if (Down(K?.digit1Key)) return 1;
            if (Down(K?.digit2Key)) return 2;
            if (Down(K?.digit3Key)) return 3;
            if (Down(K?.digit4Key)) return 4;
            return 0;
        }
    }

    /// <summary>Cursor projected onto the horizontal plane at the given height.</summary>
    public static bool TryAimPoint(Camera cam, float height, out Vector3 point)
    {
        point = default;
        if (cam == null || (M == null && CrosshairOverride == null)) return false;
        Ray ray = cam.ScreenPointToRay(PointerPosition);
        if (!new Plane(Vector3.up, new Vector3(0f, height, 0f)).Raycast(ray, out float t)) return false;
        point = ray.GetPoint(t);
        return true;
    }
}
