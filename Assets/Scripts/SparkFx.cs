using UnityEngine;

/// <summary>One spark streak: flies under gravity, shrinks and dies.</summary>
public class SparkFx : MonoBehaviour
{
    public Vector3 velocity;
    public float life = 0.3f;
    float age;

    void Update()
    {
        float dt = Time.unscaledDeltaTime; // keeps flying through hit-stop
        age += dt;
        if (age >= life) { Destroy(gameObject); return; }
        velocity += Physics.gravity * dt;
        transform.position += velocity * dt;
        transform.rotation = Quaternion.LookRotation(velocity);
        float k = 1f - age / life;
        transform.localScale = new Vector3(0.012f * k, 0.012f * k, 0.09f * k + 0.01f);
    }
}

