using UnityEngine;

/// <summary>Groups the heist's cameras so the breaker box can black them all out.</summary>
public class SecuritySystem : MonoBehaviour
{
    [SerializeField] SecurityCamera[] cameras = new SecurityCamera[2];

    public void DisableCameras(float seconds)
    {
        foreach (var cam in cameras)
            if (cam != null) cam.Disable(seconds);
    }
}
