using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using System.Collections.Generic;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
#endif

/// <summary>
/// UMP riza akisi + Mobile Ads baslatma. Kendi kendini kurar (sahne duzenlemesi yok).
/// Android cihazda gercek SDK; Editor'de simulasyon (hazir); iOS/WebGL'de pasif.
/// </summary>
public sealed class AdConsentService : MonoBehaviour
{
    public static AdConsentService Instance { get; private set; }
    public static event Action StateChanged;

    public bool PrivacyOptionsRequired { get; private set; }
    public bool CanRequestAds { get; private set; }
    public bool AdsInitialized { get; private set; }

#if UNITY_ANDROID && !UNITY_EDITOR
    private const string LogTag = "[Ads] ";
    private bool initializeStarted;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("AdConsentService");
        DontDestroyOnLoad(go);
        go.AddComponent<AdConsentService>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        if (Instance != this) return;
#if UNITY_EDITOR
        CanRequestAds = true;
        AdsInitialized = true;
        PrivacyOptionsRequired = false;
        RaiseChanged();
#elif UNITY_ANDROID
        StartAndroid();
#endif
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void RaiseChanged()
    {
        try { StateChanged?.Invoke(); }
        catch (Exception e) { Debug.LogException(e); }
    }

    public void ShowPrivacyOptionsForm(Action onClosed = null)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            ConsentForm.ShowPrivacyOptionsForm(error =>
            {
                if (error != null) Debug.LogWarning(LogTag + "Privacy options formu hatasi: " + error.Message);
                RefreshState();
                TryInitializeAds();
                onClosed?.Invoke();
            });
        }
        catch (Exception e)
        {
            Debug.LogWarning(LogTag + "Privacy options formu acilamadi: " + e);
            onClosed?.Invoke();
        }
#else
        onClosed?.Invoke();
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private void StartAndroid()
    {
        try
        {
            // UMP dahil tum SDK geri cagrilari ana thread'de.
            // v11.7.0'da obsolete isaretli ama islevsel (kaldirilmadi). Ileride
            // MobileAdsEventExecutor.ExecuteInUpdate() yoluna gecilecek.
#pragma warning disable CS0618
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
#pragma warning restore CS0618
            // Bayrak acikken UMP geri cagrilari ana thread kuyruguna duser; kuyrugu isleyen
            // nesne normalde MobileAds.Initialize icinde kurulur. Initialize UMP'den SONRA
            // cagrildigi icin kuyrugu burada, UMP cagrilarindan once kuruyoruz (cihazda dogrulandi).
            GoogleMobileAds.Common.MobileAdsEventExecutor.Initialize();

            // Onceki oturumdan riza varsa hemen baslatilabilir (Google onerisi).
            if (ConsentInformation.CanRequestAds()) RefreshStateAndInitialize();

            var request = new ConsentRequestParameters();
            if (Debug.isDebugBuild)
            {
                var cfg = AdsConfig.Load();
                var debug = new ConsentDebugSettings();
                if (cfg.DebugForceEea) debug.DebugGeography = DebugGeography.EEA;
                if (cfg.debugTestDeviceHashedIds != null && cfg.debugTestDeviceHashedIds.Count > 0)
                    debug.TestDeviceHashedIds = new List<string>(cfg.debugTestDeviceHashedIds);
                request.ConsentDebugSettings = debug;
            }

            ConsentInformation.Update(request, OnConsentInfoUpdated);
        }
        catch (Exception e)
        {
            Debug.LogWarning(LogTag + "Riza baslatma hatasi: " + e);
        }
    }

    private void OnConsentInfoUpdated(FormError updateError)
    {
        if (updateError != null)
        {
            Debug.LogWarning(LogTag + "Riza bilgisi guncellenemedi: " + updateError.Message);
            RefreshStateAndInitialize();
            return;
        }

        try
        {
            ConsentForm.LoadAndShowConsentFormIfRequired(formError =>
            {
                if (formError != null) Debug.LogWarning(LogTag + "Riza formu hatasi: " + formError.Message);
                RefreshStateAndInitialize();
            });
        }
        catch (Exception e)
        {
            Debug.LogWarning(LogTag + "Riza formu acilamadi: " + e);
            RefreshStateAndInitialize();
        }
    }

    private void RefreshStateAndInitialize()
    {
        RefreshState();
        TryInitializeAds();
    }

    private void RefreshState()
    {
        bool can = false;
        bool required = false;
        try
        {
            can = ConsentInformation.CanRequestAds();
            required = ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;
        }
        catch (Exception e)
        {
            Debug.LogWarning(LogTag + "Riza durumu okunamadi: " + e);
            return;
        }
        if (can == CanRequestAds && required == PrivacyOptionsRequired) return;
        CanRequestAds = can;
        PrivacyOptionsRequired = required;
        RaiseChanged();
    }

    private void TryInitializeAds()
    {
        if (initializeStarted || !CanRequestAds) return;
        initializeStarted = true;
        try
        {
            MobileAds.Initialize(status =>
            {
                AdsInitialized = true;
                Debug.Log(LogTag + "Mobile Ads baslatildi.");
                RaiseChanged();
            });
        }
        catch (Exception e)
        {
            initializeStarted = false;
            Debug.LogWarning(LogTag + "Mobile Ads baslatilamadi: " + e);
        }
    }
#endif
}
