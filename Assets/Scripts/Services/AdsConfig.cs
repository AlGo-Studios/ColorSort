using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reklam ayarlari. Asset: Assets/Resources/AdsConfig.asset (Resources.Load ile).
/// Test ID'leri yalnizca Debug.isDebugBuild (Editor / Development Build) iken kullanilir;
/// release build'de gecersiz ID varsa reklam devre disi kalir (test ID'sine dusulmez).
/// </summary>
[CreateAssetMenu(fileName = "AdsConfig", menuName = "ColorSort/Ads Config")]
public sealed class AdsConfig : ScriptableObject
{
    public const string TestAndroidAppId = "ca-app-pub-3940256099942544~3347511713";
    public const string TestAndroidRewardedId = "ca-app-pub-3940256099942544/5224354917";
    public const string TestIosAppId = "ca-app-pub-3940256099942544~1458002511";
    public const string TestIosRewardedId = "ca-app-pub-3940256099942544/1712485313";

    private const string TestPublisherPrefix = "ca-app-pub-3940256099942544";
    private const string IdPrefix = "ca-app-pub-";

    public string releaseAndroidAppId = "";
    public string releaseAndroidRewardedId = "";
    public string releaseIosAppId = "";
    public string releaseIosRewardedId = "";
    public int maxAdsPerDay = 3;
    public int hintsPerAd = 1;
    public bool debugForceEeaGeography = false;
    public List<string> debugTestDeviceHashedIds = new List<string>();

    private static AdsConfig cached;

    /// <summary>Asset'i yukler; yoksa varsayilanlarla calisan gecici bir ornek doner.</summary>
    public static AdsConfig Load()
    {
        if (cached != null) return cached;
        cached = Resources.Load<AdsConfig>("AdsConfig");
        if (cached == null)
        {
            cached = CreateInstance<AdsConfig>();
            cached.hideFlags = HideFlags.HideAndDontSave;
        }
        return cached;
    }

    /// <summary>Editor ve Development Build.</summary>
    public static bool UseTestIds => Debug.isDebugBuild;

    public bool DebugForceEea => Debug.isDebugBuild && debugForceEeaGeography;

    public static bool IsTestId(string id)
    {
        return !string.IsNullOrEmpty(id) && id.StartsWith(TestPublisherPrefix, System.StringComparison.Ordinal);
    }

    public bool HasValidReleaseAndroidIds =>
        IsValidAppId(releaseAndroidAppId) && IsValidUnitId(releaseAndroidRewardedId);

    private static bool IsValidAppId(string id)
    {
        return IsValidId(id, '~');
    }

    private static bool IsValidUnitId(string id)
    {
        return IsValidId(id, '/');
    }

    private static bool IsValidId(string id, char separator)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (!id.StartsWith(IdPrefix, System.StringComparison.Ordinal)) return false;
        if (IsTestId(id)) return false;
        for (int i = 0; i < id.Length; i++)
            if (char.IsWhiteSpace(id[i])) return false;
        int sep = id.IndexOf(separator);
        return sep > 0 && sep < id.Length - 1 && sep > IdPrefix.Length - 1 && id.IndexOf(separator, sep + 1) < 0;
    }

    public string AndroidAppIdFor(bool developmentBuild)
    {
        if (developmentBuild) return TestAndroidAppId;
        return IsValidAppId(releaseAndroidAppId) ? releaseAndroidAppId : "";
    }

    /// <summary>
    /// Aktif platformun odullu reklam birimi. Bos string = reklam devre disi.
    /// Editor'de Android test ID'si (simulasyon).
    /// </summary>
    public string ActiveRewardedUnitId
    {
        get
        {
#if UNITY_EDITOR
            return TestAndroidRewardedId;
#elif UNITY_ANDROID
            if (UseTestIds) return TestAndroidRewardedId;
            return IsValidUnitId(releaseAndroidRewardedId) ? releaseAndroidRewardedId : "";
#elif UNITY_IOS
            if (UseTestIds) return TestIosRewardedId;
            return IsValidUnitId(releaseIosRewardedId) ? releaseIosRewardedId : "";
#else
            return "";
#endif
        }
    }

    public int EffectiveMaxAdsPerDay => maxAdsPerDay < 1 ? 1 : maxAdsPerDay;
    public int EffectiveHintsPerAd => hintsPerAd < 1 ? 1 : hintsPerAd;
}
