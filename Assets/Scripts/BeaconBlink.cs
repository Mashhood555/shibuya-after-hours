using UnityEngine;

/// <summary>Slow red flash for the rooftop aviation beacons on the skyline.</summary>
public class BeaconBlink : MonoBehaviour
{
    [SerializeField] Renderer lamp;
    [SerializeField] float period = 1.8f;
    [SerializeField] float onFraction = 0.35f;
    [SerializeField] float phase;

    void Update()
    {
        if (lamp != null) lamp.enabled = Mathf.Repeat(Time.time / period + phase, 1f) < onFraction;
    }
}
