using UnityEngine;

public enum Sfx
{
    Footstep, CrouchRustle, Roll, KnifeSlash, BatonSwing, BatonParry, TaserSnap,
    PistolSuppressed, PistolUnsuppressed, Reload, DecoyClink, GuardRadio
}

/// <summary>
/// One-shot sound effects from a small pooled set of sources, plus the looping city bed.
/// Clips are assigned in the Inspector; camera and breaker hums are AudioSources on those objects.
/// </summary>
public class GameAudio : MonoBehaviour
{
    public static GameAudio Instance { get; private set; }

    [SerializeField] AudioClip footstep;
    [SerializeField] AudioClip crouchRustle;
    [SerializeField] AudioClip roll;
    [SerializeField] AudioClip knifeSlash;
    [SerializeField] AudioClip batonSwing;
    [SerializeField] AudioClip batonParry;
    [SerializeField] AudioClip taserSnap;
    [SerializeField] AudioClip pistolSuppressed;
    [SerializeField] AudioClip pistolUnsuppressed;
    [SerializeField] AudioClip reload;
    [SerializeField] AudioClip decoyClink;
    [SerializeField] AudioClip guardRadio;
    [SerializeField] AudioClip cityHum;

    const int Voices = 12;
    readonly AudioSource[] pool = new AudioSource[Voices];
    int next;
    float radioReadyAt;

    void Awake()
    {
        Instance = this;
        for (int i = 0; i < Voices; i++)
        {
            var go = new GameObject("Voice " + i);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0.6f;
            s.dopplerLevel = 0f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 14f; // the camera sits about 13 m from the operator
            s.maxDistance = 40f;
            pool[i] = s;
        }

        if (cityHum != null)
        {
            var bed = gameObject.AddComponent<AudioSource>();
            bed.clip = cityHum;
            bed.loop = true;
            bed.volume = 0.25f;
            bed.spatialBlend = 0f;
            bed.Play();
        }
    }

    void OnEnable() => SoundRipple.NoiseEmitted += OnNoise;
    void OnDisable() => SoundRipple.NoiseEmitted -= OnNoise;
    void OnDestroy() { if (Instance == this) Instance = null; }

    // Alarms and decoy landings are already announced on the noise bus.
    void OnNoise(NoiseEvent noise)
    {
        if (noise.Kind == NoiseKind.Decoy) Play(Sfx.DecoyClink, noise.Position);
        else if (noise.Kind == NoiseKind.Alarm && Time.unscaledTime >= radioReadyAt)
        {
            radioReadyAt = Time.unscaledTime + 0.5f;
            Play(Sfx.GuardRadio, noise.Position);
        }
    }

    public static void Play(Sfx sfx, Vector3 position, float volume = 1f)
    {
        if (Instance != null) Instance.PlayInternal(sfx, position, volume);
    }

    void PlayInternal(Sfx sfx, Vector3 position, float volume)
    {
        AudioClip clip = ClipFor(sfx);
        if (clip == null) return;
        AudioSource s = pool[next];
        next = (next + 1) % Voices;
        s.transform.position = position;
        s.clip = clip;
        s.volume = volume;
        s.pitch = Random.Range(0.95f, 1.05f);
        s.Play();
    }

    AudioClip ClipFor(Sfx sfx)
    {
        switch (sfx)
        {
            case Sfx.Footstep: return footstep;
            case Sfx.CrouchRustle: return crouchRustle;
            case Sfx.Roll: return roll;
            case Sfx.KnifeSlash: return knifeSlash;
            case Sfx.BatonSwing: return batonSwing;
            case Sfx.BatonParry: return batonParry;
            case Sfx.TaserSnap: return taserSnap;
            case Sfx.PistolSuppressed: return pistolSuppressed;
            case Sfx.PistolUnsuppressed: return pistolUnsuppressed;
            case Sfx.Reload: return reload;
            case Sfx.DecoyClink: return decoyClink;
            case Sfx.GuardRadio: return guardRadio;
            default: return null;
        }
    }
}
