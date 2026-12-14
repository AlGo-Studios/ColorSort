using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Android build oncesi: AdMob app ID'sini Google Mobile Ads ayar asset'ine yazar.
/// Development build -> test app ID. Release build'de gecerli release ID yoksa build durur.
/// System.Reflection yok: ayar sinifi internal oldugundan SerializedObject kullanilir.
/// </summary>
public sealed class AdsBuildGuard : IPreprocessBuildWithReport
{
    private const string SettingsPath = "Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings.asset";
    private const string AppIdProperty = "adMobAndroidAppId";
    private const string Tag = "[Ads] ";

    public int callbackOrder => -100;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.Android) return;

        bool development = (report.summary.options & BuildOptions.Development) != 0;
        var config = Resources.Load<AdsConfig>("AdsConfig");

        string appId;
        if (development)
        {
            appId = AdsConfig.TestAndroidAppId;
            if (config == null)
                Debug.LogWarning(Tag + "AdsConfig asset'i bulunamadi (Assets/Resources/AdsConfig.asset); Development build test ID ile devam ediyor.");
        }
        else
        {
            if (config == null)
                throw new BuildFailedException(Tag + "AdsConfig asset'i bulunamadi. Release build icin AdsConfig'e gercek AdMob ID'lerini girin ya da Development Build alin. / AdsConfig asset is missing: enter real AdMob IDs in AdsConfig or use a Development Build.");
            if (!config.HasValidReleaseAndroidIds)
                throw new BuildFailedException(Tag + "Release build icin AdsConfig'e gercek AdMob ID'lerini girin ya da Development Build alin. / Enter real AdMob IDs (non-test) in AdsConfig for a release build, or use a Development Build.");
            appId = config.AndroidAppIdFor(false);
        }

        var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>(SettingsPath);
        if (settings == null)
        {
            string msg = Tag + "Google Mobile Ads ayar asset'i bulunamadi: " + SettingsPath;
            if (development) { Debug.LogWarning(msg); return; }
            throw new BuildFailedException(msg);
        }

        var so = new SerializedObject(settings);
        var prop = so.FindProperty(AppIdProperty);
        if (prop == null)
        {
            string msg = Tag + "GoogleMobileAdsSettings icinde '" + AppIdProperty + "' alani yok (plugin surumu degismis olabilir).";
            if (development) { Debug.LogWarning(msg); return; }
            throw new BuildFailedException(msg);
        }

        if (prop.stringValue != appId)
        {
            prop.stringValue = appId;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log(Tag + "AdMob Android app ID ayarlandi (" + (development ? "test" : "release") + ").");
        }
    }
}
