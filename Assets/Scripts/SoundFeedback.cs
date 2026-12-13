using UnityEngine;

/// <summary>Harici ses dosyası gerektirmeden hafif dokunma/kazanma sesleri ve titreşim üretir.</summary>
public static class SoundFeedback
{
    private static AudioSource source;
    private static AudioClip pickupClip;
    private static AudioClip swapClip;
    private static AudioClip winClip;

    public static void PlayPickup()
    {
        EnsureInitialized();
        if (GameSettings.SoundEnabled && source != null && pickupClip != null)
            source.PlayOneShot(pickupClip, 0.25f);
    }

    public static void PlaySwap()
    {
        EnsureInitialized();
        if (GameSettings.SoundEnabled && source != null && swapClip != null)
            source.PlayOneShot(swapClip, 0.35f);
        TriggerHaptic();
    }

    public static void PlayWin()
    {
        EnsureInitialized();
        if (GameSettings.SoundEnabled && source != null && winClip != null)
            source.PlayOneShot(winClip, 0.45f);
        TriggerHaptic();
    }

    public static void TriggerHaptic()
    {
        if (!GameSettings.HapticsEnabled) return;
#if UNITY_ANDROID || UNITY_IOS
        Handheld.Vibrate();
#endif
    }

    private static void EnsureInitialized()
    {
        if (source != null) return;

        var go = new GameObject("SoundFeedback");
        Object.DontDestroyOnLoad(go);
        source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;

        pickupClip = CreateTone("PickupTone", 520f, 640f, 0.045f);
        swapClip = CreateTone("SwapTone", 420f, 560f, 0.07f);
        winClip = CreateWinChord();
    }

    private static AudioClip CreateTone(string name, float startHz, float endHz, float duration)
    {
        const int sampleRate = 22050;
        int count = Mathf.CeilToInt(sampleRate * duration);
        var samples = new float[count];
        float phase = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float freq = Mathf.Lerp(startHz, endHz, t);
            phase += 2f * Mathf.PI * freq / sampleRate;
            float env = Mathf.Sin(Mathf.PI * t);
            samples[i] = Mathf.Sin(phase) * env;
        }

        var clip = AudioClip.Create(name, count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static AudioClip CreateWinChord()
    {
        const int sampleRate = 22050;
        const float duration = 0.36f;
        int count = Mathf.CeilToInt(sampleRate * duration);
        var samples = new float[count];
        float[] notes = { 523.25f, 659.25f, 783.99f }; // C5, E5, G5

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float env = (1f - t) * Mathf.Clamp01(t * 16f);
            float val = 0f;
            for (int n = 0; n < notes.Length; n++)
            {
                if (t >= n * 0.12f)
                    val += Mathf.Sin(2f * Mathf.PI * notes[n] * i / sampleRate);
            }
            samples[i] = (val / notes.Length) * env;
        }

        var clip = AudioClip.Create("WinChord", count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
