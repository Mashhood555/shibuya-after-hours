using UnityEngine;

/// <summary>Groups the heist's cameras so the breaker box can black them all out.</summary>
public class SecuritySystem : MonoBehaviour
{
    [SerializeField] SecurityCamera[] cameras = new SecurityCamera[2];

    public int Total => cameras.Length;

    public int Online
    {
        get
        {
            int n = 0;
            foreach (var cam in cameras)
                if (cam != null && cam.IsOnline) n++;
            return n;
        }
    }

    public void DisableCameras(float seconds)
    {
        foreach (var cam in cameras)
            if (cam != null) cam.Disable(seconds);
    }
}
