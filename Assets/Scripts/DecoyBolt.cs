using UnityEngine;

/// <summary>Thrown metal bolt: flies a ballistic arc and makes a noise where it lands.</summary>
public class DecoyBolt : MonoBehaviour
{
    const float NoiseRadius = 7f;
    Vector3 velocity;
    float floor;
    bool landed;

    public static void Throw(Vector3 from, Vector3 target)
    {
        var bolt = VisualKit.Part(PrimitiveType.Cylinder, VisualKit.TransientRoot, "Decoy Bolt", from,
            new Vector3(0.07f, 0.08f, 0.07f), VisualKit.Lit(new Color(0.65f, 0.66f, 0.7f), 0.7f, 1f));
        var decoy = bolt.gameObject.AddComponent<DecoyBolt>();
        float time = Mathf.Clamp(Vector3.Distance(from, target) / 11f, 0.25f, 0.9f);
        decoy.velocity = (target - from) / time - 0.5f * Physics.gravity * time;
        decoy.floor = target.y;
    }

    void Update()
    {
        if (landed) return;
        float dt = Time.deltaTime;
        velocity += Physics.gravity * dt;
        Vector3 step = velocity * dt;
        float len = step.magnitude;
        if (len <= 0f) return;

        if (WorldQuery.WallDistance(transform.position, step / len, len) < len)
        {
            velocity = new Vector3(0f, Mathf.Min(0f, velocity.y), 0f); // drop at the foot of the wall
            return;
        }

        Vector3 next = transform.position + step;
        if (next.y <= floor && velocity.y < 0f)
        {
            next.y = floor;
            landed = true;
            SoundRipple.Emit(next, NoiseRadius, NoiseKind.Decoy, gameObject);
            Destroy(gameObject, 4f);
        }
        transform.position = next;
        transform.Rotate(540f * dt, 0f, 0f);
    }
}
