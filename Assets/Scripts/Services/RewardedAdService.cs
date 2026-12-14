using System;
using System.Collections;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using GoogleMobileAds.Api;
#endif

/// <summary>
/// Odullu reklam: tek reklam preload, backoff'lu yeniden deneme, gunluk sinir, 55 dk son kullanma.
/// Odul YALNIZCA SDK'nin odul geri cagrisinda verilir. Android cihazda gercek SDK;
/// Editor'de simulasyon; iOS/WebGL'de desteklenmez.
/// </summary>
public sealed class RewardedAdService : MonoBehaviour
{
    public const string DayPrefKey = "AdLimitDay";
    public const string CountPrefKey = "AdLimitCount";

    private const string LogTag = "[Ads] ";

    public static RewardedAdService Instance { get; private set; }
    public static event Action StateChanged;

#if UNITY_EDITOR || UNITY_ANDROID
    public bool IsSupported => true;
#else
    public bool IsSupported => false;
#endif

    public bool IsShowing { get; private set; }
    public int MaxPerDay => limit != null ? limit.MaxPerDay : DailyAdLimit.DefaultMaxPerDay;
    public int RemainingToday => limit != null ? limit.RemainingToday(DateTime.Now) : 0;

    public bool IsReady
    {
        get
        {
            if (!IsSupported || IsShowing || RemainingToday <= 0) return false;
#if UNITY_EDITOR
            return true;
#elif UNITY_ANDROID
            var consent = AdConsentService.Instance;
            return consent != null && consent.CanRequestAds && ad != null && !IsExpired && SafeCanShow();
#else
            return false;
#endif
        }
    }

    private AdsConfig config;
    private DailyAdLimit limit;
    private Action<bool> pendingFinish;
    private bool rewardedThisShow;
    private int lastRemaining = -1;
    private bool lastReady;
    private bool lastShowing;

#if UNITY_ANDROID && !UNITY_EDITOR
    private const float ExpirySeconds = 55f * 60f;
    private static readonly float[] BackoffSeconds = { 5f, 10f, 20f, 40f, 60f };

    private RewardedAd ad;
    private float loadedAt;
    private DateTime loadedAtUtc;
    private bool loading;
    private int backoffIndex;
    private Coroutine retryRoutine;
    private Coroutine expiryRoutine;

    private bool IsExpired =>
        Time.realtimeSinceStartup - loadedAt > ExpirySeconds ||
        (DateTime.UtcNow - loadedAtUtc).TotalSeconds > ExpirySeconds;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("RewardedAdService");
        DontDestroyOnLoad(go);
        go.AddComponent<RewardedAdService>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        config = AdsConfig.Load();
        limit = new DailyAdLimit(
            config.EffectiveMaxAdsPerDay,
            PlayerPrefs.GetInt(DayPrefKey, 0),
            PlayerPrefs.GetInt(CountPrefKey, 0));
    }

    private void Start()
    {
        if (Instance != this) return;
        AdConsentService.StateChanged += OnConsentChanged;
        EnsureLoaded();
        NotifyIfChanged();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        AdConsentService.StateChanged -= OnConsentChanged;
#if UNITY_ANDROID && !UNITY_EDITOR
        DestroyAd();
        StopAllCoroutines();
        retryRoutine = null;
#endif
        Instance = null;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused || Instance != this) return;
        EnsureLoaded();
        NotifyIfChanged();
    }

    private void OnConsentChanged()
    {
        EnsureLoaded();
        NotifyIfChanged();
    }

    /// <summary>Gerekirse yuklemeyi (yeniden) baslatir; limit doluysa yuklemez.</summary>
    public void EnsureLoaded()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        var consent = AdConsentService.Instance;
        if (consent == null) return;
        if (!consent.CanRequestAds)
        {
            if (!IsShowing)
            {
                DestroyAd();
                StopRetry();
            }
            return;
        }
        if (!consent.AdsInitialized) return;
        if (IsShowing || loading) return;
        if (RemainingToday <= 0) return;
        if (ad != null)
        {
            if (!IsExpired && SafeCanShow()) return;
            DestroyAd();
        }
        if (retryRoutine != null) return; // geri cekilme bekleniyor
        LoadAd();
#endif
    }

    /// <summary>
    /// Hemen gosterilemiyorsa false doner ve onFinished CAGRILMAZ. Aksi halde true doner;
    /// onFinished(rewarded) tam bir kez ana thread'de cagrilir.
    /// </summary>
    public bool TryShow(Action<bool> onFinished)
    {
        if (!IsReady)
        {
            EnsureLoaded();
            NotifyIfChanged();
            return false;
        }
        pendingFinish = onFinished ?? (_ => { });
        rewardedThisShow = false;
        IsShowing = true;
#if UNITY_ANDROID && !UNITY_EDITOR
        StopExpiryTimer();
#endif

#if UNITY_EDITOR
        NotifyIfChanged();
        StartCoroutine(SimulateShow());
        return true;
#elif UNITY_ANDROID
        try
        {
            var shown = ad;
            shown.OnAdFullScreenContentClosed += () => FinishShow(shown);
            shown.OnAdFullScreenContentFailed += error =>
            {
                Debug.LogWarning(LogTag + "Reklam gosterilemedi: " + (error != null ? error.GetMessage() : "bilinmeyen hata"));
                FinishShow(shown);
            };
            NotifyIfChanged();
            shown.Show(reward => GrantReward());
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning(LogTag + "Show hatasi: " + e);
            FinishShow(ad);
            return true; // onFinished(false) cagrildi
        }
#else
        IsShowing = false;
        pendingFinish = null;
        return false;
#endif
    }

    private void GrantReward()
    {
        if (rewardedThisShow) return;
        if (limit.TryRecord(DateTime.Now))
        {
            rewardedThisShow = true;
            PlayerPrefs.SetInt(DayPrefKey, limit.DayKey);
            PlayerPrefs.SetInt(CountPrefKey, limit.Count);
            PlayerPrefs.Save();
            LevelProgress.AddHints(config.EffectiveHintsPerAd);
        }
        NotifyIfChanged();
    }

    private void CompleteShow()
    {
        var finish = pendingFinish;
        pendingFinish = null;
        bool rewarded = rewardedThisShow;
        rewardedThisShow = false;
        IsShowing = false;
        NotifyIfChanged();
        if (finish == null) return;
        try { finish(rewarded); }
        catch (Exception e) { Debug.LogException(e); }
    }

#if UNITY_EDITOR
    private IEnumerator SimulateShow()
    {
        yield return new WaitForSecondsRealtime(0.5f);
        try { GrantReward(); }
        finally { CompleteShow(); }
    }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
    private bool SafeCanShow()
    {
        try { return ad != null && ad.CanShowAd(); }
        catch (Exception) { return false; }
    }

    private void FinishShow(RewardedAd shown)
    {
        if (pendingFinish == null) return; // zaten tamamlandi (closed + failed cift tetik)
        if (shown != null && shown == ad)
        {
            DestroyAd();
        }
        else if (shown != null)
        {
            try { shown.Destroy(); } catch (Exception) { }
        }
        CompleteShow();
        EnsureLoaded();
    }

    private void DestroyAd()
    {
        StopExpiryTimer();
        if (ad == null) return;
        try { ad.Destroy(); } catch (Exception) { }
        ad = null;
    }

    private void LoadAd()
    {
        string unitId = config.ActiveRewardedUnitId;
        if (string.IsNullOrEmpty(unitId))
        {
            Debug.LogWarning(LogTag + "Gecerli odullu reklam birimi yok; reklam devre disi.");
            return;
        }

        loading = true;
        try
        {
            RewardedAd.Load(unitId, new AdRequest(), (loaded, error) =>
            {
                loading = false;
                if (this == null || Instance != this)
                {
                    if (loaded != null) { try { loaded.Destroy(); } catch (Exception) { } }
                    return;
                }
                var c = AdConsentService.Instance;
                if (c == null || !c.CanRequestAds)
                {
                    if (loaded != null) { try { loaded.Destroy(); } catch (Exception) { } }
                    NotifyIfChanged();
                    return;
                }
                if (error != null || loaded == null)
                {
                    Debug.LogWarning(LogTag + "Reklam yuklenemedi: " + (error != null ? error.GetMessage() : "bos yanit"));
                    ScheduleRetry();
                    NotifyIfChanged();
                    return;
                }
                DestroyAd();
                ad = loaded;
                loadedAt = Time.realtimeSinceStartup;
                loadedAtUtc = DateTime.UtcNow;
                backoffIndex = 0;
                if (Debug.isDebugBuild) Debug.Log(LogTag + "Odullu reklam yuklendi.");
                StopExpiryTimer();
                expiryRoutine = StartCoroutine(ExpireAfter());
                NotifyIfChanged();
            });
        }
        catch (Exception e)
        {
            loading = false;
            Debug.LogWarning(LogTag + "Yukleme hatasi: " + e);
            ScheduleRetry();
        }
    }

    private void ScheduleRetry()
    {
        if (retryRoutine != null) return;
        float delay = BackoffSeconds[Mathf.Min(backoffIndex, BackoffSeconds.Length - 1)];
        if (backoffIndex < BackoffSeconds.Length - 1) backoffIndex++;
        retryRoutine = StartCoroutine(RetryAfter(delay));
    }

    private void StopRetry()
    {
        if (retryRoutine == null) return;
        StopCoroutine(retryRoutine);
        retryRoutine = null;
    }

    private void StopExpiryTimer()
    {
        if (expiryRoutine == null) return;
        StopCoroutine(expiryRoutine);
        expiryRoutine = null;
    }

    private IEnumerator ExpireAfter()
    {
        yield return new WaitForSecondsRealtime(ExpirySeconds);
        expiryRoutine = null;
        if (IsShowing) yield break;
        DestroyAd();
        NotifyIfChanged();
        EnsureLoaded();
    }

    private IEnumerator RetryAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        retryRoutine = null;
        EnsureLoaded();
    }
#endif

    private void NotifyIfChanged()
    {
        int remaining = RemainingToday;
        bool ready = IsReady;
        if (remaining == lastRemaining && ready == lastReady && IsShowing == lastShowing) return;
        lastRemaining = remaining;
        lastReady = ready;
        lastShowing = IsShowing;
        try { StateChanged?.Invoke(); }
        catch (Exception e) { Debug.LogException(e); }
    }
}
