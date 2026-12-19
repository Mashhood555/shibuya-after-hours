using System.Collections.Generic;
using UnityEngine;

/// <summary>Anything the pistol can hit.</summary>
public interface IShootable
{
    void OnShot(bool suppressed, Vector3 from);
}

/// <summary>Anything used with E. HoldTime 0 means a single press.</summary>
public interface IInteractable
{
    string Prompt { get; }
    Vector3 Position { get; }
    float Range { get; }
    float HoldTime { get; }
    bool CanInteract { get; }
    void Interact();
}

/// <summary>Restored in place by the instant Retry.</summary>
public interface IResettable
{
    void ResetState();
}

/// <summary>Static registries, so no scene searches are needed.</summary>
public static class Registry
{
    public static readonly List<IInteractable> Interactables = new List<IInteractable>();
    public static readonly List<IResettable> Resettables = new List<IResettable>();

    // Keeps statics clean when Enter Play Mode skips the domain reload.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear()
    {
        Interactables.Clear();
        Resettables.Clear();
    }

    public static void Add(object o)
    {
        if (o is IInteractable i && !Interactables.Contains(i)) Interactables.Add(i);
        if (o is IResettable r && !Resettables.Contains(r)) Resettables.Add(r);
    }

    public static void Remove(object o)
    {
        if (o is IInteractable i) Interactables.Remove(i);
        if (o is IResettable r) Resettables.Remove(r);
    }
}
