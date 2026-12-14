#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;

/// <summary>Harici ses dosyası gerektirmeden hafif dokunma/kazanma sesleri ve titreşim üretir.</summary>
public static class SoundFeedback
{
    private static AudioSource source;
    private static AudioClip pickupClip;
    private static AudioClip swapClip;
    private static AudioClip winClip;

#if UNITY_ANDROID && !UNITY_EDITOR
    private const long HapticDurationMs = 18L;
    private static bool androidHapticInitialized;
    private static bool androidHapticAvailable;
    private static int androidSdkInt;
    private static int androidDefaultAmplitude = -1;
    private static AndroidJavaObject androidVibrator;
    private static AndroidJavaClass androidVibrationEffectClass;
#elif UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void _HapticLight();
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        source = null;
        pickupClip = null;
        swapClip = null;
        winClip = null;
#if UNITY_ANDROID && !UNITY_EDITOR
        DisableAndroidHaptic();
        androidHapticInitialized = false;
        androidSdkInt = 0;
        androidDefaultAmplitude = -1;
#endif
    }

    public static void PlayPickup()
    {
        if (!GameSettings.SoundEnabled) return;
        EnsureInitialized();
        if (source != null && pickupClip != null)
            source.PlayOneShot(pickupClip, 0.25f);
    }

    public static void PlaySwap()
    {
        if (GameSettings.SoundEnabled)
        {
            EnsureInitialized();
            if (source != null && swapClip != null)
                source.PlayOneShot(swapClip, 0.35f);
        }
        TriggerHaptic();
    }

    public static void PlayWin()
    {
        if (GameSettings.SoundEnabled)
        {
            EnsureInitialized();
            if (source != null && winClip != null)
                source.PlayOneShot(winClip, 0.45f);
        }
        TriggerHaptic();
    }

    public static void TriggerHaptic()
    {
        if (!GameSettings.HapticsEnabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR
        TriggerAndroidHaptic();
#elif UNITY_IOS && !UNITY_EDITOR
        _HapticLight();
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static void TriggerAndroidHaptic()
    {
        if (!androidHapticInitialized)
            InitAndroidHaptic();

        if (!androidHapticAvailable || androidVibrator == null)
            return;

        try
        {
            if (androidSdkInt >= 26 && androidVibrationEffectClass != null)
            {
                using (var effect = androidVibrationEffectClass.CallStatic<AndroidJavaObject>(
                    "createOneShot", HapticDurationMs, androidDefaultAmplitude))
                {
                    if (effect != null)
                        androidVibrator.Call("vibrate", effect);
                }
            }
            else
            {
                androidVibrator.Call("vibrate", HapticDurationMs);
            }
        }
        catch
        {
            DisableAndroidHaptic();
        }
    }

    private static void InitAndroidHaptic()
    {
        androidHapticInitialized = true;
        androidHapticAvailable = false;

        try
        {
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                androidSdkInt = version.GetStatic<int>("SDK_INT");
            }

            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                if (currentActivity == null)
                    return;

                androidVibrator = currentActivity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (androidVibrator == null)
                    return;

                bool hasVibrator = androidVibrator.Call<bool>("hasVibrator");
                if (!hasVibrator)
                {
                    DisableAndroidHaptic();
                    return;
                }
            }

            if (androidSdkInt >= 26)
            {
                androidVibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect");
                androidDefaultAmplitude = androidVibrationEffectClass.GetStatic<int>("DEFAULT_AMPLITUDE");
            }

            androidHapticAvailable = true;
        }
        catch
        {
            DisableAndroidHaptic();
        }
    }

    private static void DisableAndroidHaptic()
    {
        androidHapticAvailable = false;

        if (androidVibrator != null)
        {
            try { androidVibrator.Dispose(); } catch { }
            androidVibrator = null;
        }

        if (androidVibrationEffectClass != null)
        {
            try { androidVibrationEffectClass.Dispose(); } catch { }
            androidVibrationEffectClass = null;
        }
    }

    // Unity yalnızca projede Handheld.Vibrate referansı bulunduğunda AndroidManifest.xml içine
    // android.permission.VIBRATE iznini otomatik ekler. Bu metot çalışma zamanında hiç çağrılmaz;
    // JNI Vibrator çağrılarının gerekli izne sahip olması için Android derlemesinde tutulur.
    [UnityEngine.Scripting.Preserve]
    private static void PreserveAndroidVibratePermission()
    {
        Handheld.Vibrate();
    }
#endif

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
        const float noteAttackSec = 0.008f;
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
                float noteStartT = n * 0.12f;
                if (t >= noteStartT)
                {
                    float noteTimeSec = (t - noteStartT) * duration;
                    float noteEnv = Mathf.Clamp01(noteTimeSec / noteAttackSec);
                    val += Mathf.Sin(2f * Mathf.PI * notes[n] * noteTimeSec) * noteEnv;
                }
            }
            samples[i] = Mathf.Clamp((val / notes.Length) * env, -1f, 1f);
        }

        var clip = AudioClip.Create("WinChord", count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
