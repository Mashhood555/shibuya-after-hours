using UnityEngine;

/// <summary>Cosmetic ballistic hop for an ejected shell.</summary>
public class ShellCasing : MonoBehaviour
{
    [HideInInspector] public Vector3 velocity;
    float floor;

    void Start() => floor = PlayerController.Instance != null ? PlayerController.Instance.transform.position.y + 0.02f : 0f;

    void Update()
    {
        velocity += Physics.gravity * Time.deltaTime;
        Vector3 p = transform.position + velocity * Time.deltaTime;
        if (p.y < floor) { p.y = floor; velocity = Vector3.zero; return; }
        transform.position = p;
        transform.Rotate(720f * Time.deltaTime, 0f, 0f);
    }
}
