using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A recessed shadow booth or server alcove. A pure box test (no collider), so it never
/// blocks sight lines, gunfire or the NavMesh. See PlayerController.InShadow.
/// </summary>
public class ShadowAlcove : MonoBehaviour
{
    static readonly List<ShadowAlcove> All = new List<ShadowAlcove>();

    [Tooltip("Floor footprint in local X / Z, in metres.")]
    [SerializeField] Vector2 size = new Vector2(1.4f, 1.4f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => All.Clear();

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public static bool Contains(Vector3 point)
    {
        foreach (var alcove in All)
        {
            // Assumes unit scale on the alcove object.
            Vector3 local = alcove.transform.InverseTransformPoint(point);
            if (Mathf.Abs(local.x) <= alcove.size.x * 0.5f && Mathf.Abs(local.z) <= alcove.size.y * 0.5f) return true;
        }
        return false;
    }

    void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.3f, 1f, 0.6f, 0.5f);
        Gizmos.DrawWireCube(new Vector3(0f, 1f, 0f), new Vector3(size.x, 2f, size.y));
    }
}
