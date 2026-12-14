using System;
using System.Collections;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using GooglePlayGames;
using GooglePlayGames.BasicApi;
using GooglePlayGames.BasicApi.SavedGame;
#endif

/// <summary>
/// Google Play Games v2: sessiz giris + bulut kayit (Saved Games). Kendi kendini kurar (sahne duzenlemesi yok).
/// Yalnizca Android cihazda aktif; Editor/iOS/WebGL'de Status = Unavailable ve tum metotlar no-op.
/// Basari (achievements) kapsam disi; ileride SignedIn sonrasinda buraya eklenir.
/// </summary>
public class PlayGamesService : MonoBehaviour
{
    public enum CloudStatus { Unavailable, NotConfigured, SignedOut, SigningIn, SignedIn }

    public static PlayGamesService Instance { get; private set; }
    public static event Action StatusChanged;

    public CloudStatus Status { get; private set; } = CloudStatus.Unavailable;
    public bool CanManualSignIn => Status == CloudStatus.SignedOut;

    private const string LogTag = "[PlayGames] ";
    private const string SavedGameName = "colorsort_progress";
    private const float DebounceSeconds = 5f;

    private bool dirty;
    private bool busy;
    private bool applying;
    private bool newerAppLogged;
    private Coroutine debounce;
    private LevelList cachedLevelList;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("PlayGamesService");
        DontDestroyOnLoad(go);
        go.AddComponent<PlayGamesService>();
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
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
#pragma warning disable CS0618 // ApplicationIdInitialized isaretli eski (obsolete) ama islevsel
            bool configured = GameInfo.ApplicationIdInitialized();
#pragma warning restore CS0618
            if (!configured)
            {
                SetStatus(CloudStatus.NotConfigured);
                Debug.Log(LogTag + "App ID ayarlanmamis; bulut kayit devre disi.");
                return;
            }

            LevelProgress.ProgressChanged += OnProgressChanged;
            LevelProgress.ProgressReset += OnProgressReset;

            SetStatus(CloudStatus.SigningIn);
            PlayGamesPlatform.Activate();
            PlayGamesPlatform.Instance.Authenticate(OnAuth); // sessiz giris
        }
        catch (Exception e)
        {
            Debug.LogWarning(LogTag + "Baslatma hatasi: " + e);
            SetStatus(CloudStatus.Unavailable);
        }
#endif
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            LevelProgress.ProgressChanged -= OnProgressChanged;
            LevelProgress.ProgressReset -= OnProgressReset;
            Instance = null;
        }
    }

    public void ManualSignIn()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (Status != CloudStatus.SignedOut) return;
        try
        {
            SetStatus(CloudStatus.SigningIn);
            PlayGamesPlatform.Instance.ManuallyAuthenticate(OnAuth);
        }
        catch (Exception e)
        {
            Debug.LogWarning(LogTag + "Manuel giris hatasi: " + e);
            SetStatus(CloudStatus.SignedOut);
        }
#endif
    }

    private void SetStatus(CloudStatus s)
    {
        if (Status == s) return;
        Status = s;
        try { StatusChanged?.Invoke(); }
        catch (Exception e) { Debug.LogWarning(LogTag + "StatusChanged hatasi: " + e); }
    }

    // ---- Degisiklik takibi (platformdan bagimsiz; Unavailable'da hic abone olunmaz) ----

    private void OnProgressChanged()
    {
        if (applying) return;
        dirty = true;
        RestartDebounce();
    }

    private void OnProgressReset()
    {
        if (applying) return;
        dirty = true;
        StopDebounce();
        RequestSync(); // reset gecikmesiz
    }

    private void RestartDebounce()
    {
        StopDebounce();
        debounce = StartCoroutine(DebounceRoutine());
    }

    private void StopDebounce()
    {
        if (debounce != null) { StopCoroutine(debounce); debounce = null; }
    }

    private IEnumerator DebounceRoutine()
    {
        yield return new WaitForSecondsRealtime(DebounceSeconds);
        debounce = null;
        RequestSync();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) Flush();
    }

    private void OnApplicationQuit()
    {
        Flush();
    }

    private void Flush()
    {
        if (!dirty) return;
        StopDebounce();
        RequestSync();
    }

    private int TotalLevels
    {
        get
        {
            if (cachedLevelList == null)
            {
                var lists = Resources.FindObjectsOfTypeAll<LevelList>();
                if (lists != null && lists.Length > 0) cachedLevelList = lists[0];
            }
            return cachedLevelList != null && cachedLevelList.Levels != null && cachedLevelList.Levels.Count > 0
                ? cachedLevelList.Levels.Count
                : LevelProgress.DefaultTotalLevels;
        }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    // GPGS v2 Android: tum geri cagrilar PlayGamesHelperObject.RunOnGameThread ile ana thread'e tasinir
    // (AndroidClient.Authenticate -> AsOnGameThreadCallback; AndroidSavedGameClient -> ToOnGameThread).

    private void OnAuth(SignInStatus status)
    {
        try
        {
            if (status == SignInStatus.Success)
            {
                Debug.Log(LogTag + "Giris basarili.");
                SetStatus(CloudStatus.SignedIn);
                dirty = true; // acilista da bir kez esitle
                RequestSync();
            }
            else
            {
                Debug.Log(LogTag + "Giris yapilmadi: " + status);
                SetStatus(CloudStatus.SignedOut);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning(LogTag + "OnAuth hatasi: " + e);
        }
    }

    /// <summary>Tek kod yolu: ac -> oku -> birlestir -> uygula -> gerekirse yaz. Ayni anda tek islem.</summary>
    private void RequestSync()
    {
        if (Status != CloudStatus.SignedIn) return; // giris olunca zaten tam esitleme yapilir
        if (busy) { dirty = true; return; }
        try
        {
            busy = true;
            dirty = false;
            PlayGamesPlatform.Instance.SavedGame.OpenWithManualConflictResolution(
                SavedGameName, DataSource.ReadCacheOrNetwork, true, OnConflict, OnOpened);
        }
        catch (Exception e)
        {
            Debug.LogWarning(LogTag + "Acma hatasi: " + e);
            FinishOperation(false);
        }
    }

    private void FinishOperation(bool ok)
    {
        busy = false;
        if (!ok) dirty = true; // yerel veri korunur; sonraki degisiklik/pause'da tekrar denenir
        else if (dirty) RestartDebounce(); // islem sirasinda yeni degisiklik geldi
    }

    private void OnConflict(IConflictResolver resolver, ISavedGameMetadata original, byte[] originalData,
        ISavedGameMetadata unmerged, byte[] unmergedData)
    {
        try
        {
            var a = CloudSaveData.FromBytes(originalData);
            var b = CloudSaveData.FromBytes(unmergedData);
            var merged = CloudSaveData.Merge(a, b);

            // Yeni veriye sahip metadata; esitse / belirsizse original
            ISavedGameMetadata chosen = original;
            if (a == null && b != null) chosen = unmerged;
            else if (a != null && b != null && b.savedAtUtcTicks > a.savedAtUtcTicks) chosen = unmerged;

            if (merged != null && !merged.IsFromNewerApp)
            {
                var update = new SavedGameMetadataUpdate.Builder()
                    .WithUpdatedDescription("ColorSort progress").Build();
                resolver.ResolveConflict(chosen, update, merged.ToBytes());
            }
            else
            {
                resolver.ChooseMetadata(chosen);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning(LogTag + "Catisma cozum hatasi: " + e);
            try { resolver.ChooseMetadata(original); }
            catch (Exception e2) { Debug.LogWarning(LogTag + "ChooseMetadata hatasi: " + e2); }
        }
    }

    private void OnOpened(SavedGameRequestStatus status, ISavedGameMetadata metadata)
    {
        try
        {
            if (status != SavedGameRequestStatus.Success)
            {
                Debug.LogWarning(LogTag + "Kayit acilamadi: " + status);
                FinishOperation(false);
                return;
            }
            PlayGamesPlatform.Instance.SavedGame.ReadBinaryData(metadata,
                (s, data) => OnRead(s, metadata, data));
        }
        catch (Exception e)
        {
            Debug.LogWarning(LogTag + "OnOpened hatasi: " + e);
            FinishOperation(false);
        }
    }

    private void OnRead(SavedGameRequestStatus status, ISavedGameMetadata metadata, byte[] data)
    {
        try
        {
            if (status != SavedGameRequestStatus.Success)
            {
                Debug.LogWarning(LogTag + "Kayit okunamadi: " + status);
                FinishOperation(false);
                return;
            }

            int total = TotalLevels;
            var remote = CloudSaveData.FromBytes(data); // bos/bozuk = ilk kez
            var local = LevelProgress.ToSnapshot(total);
            var merged = CloudSaveData.Merge(local, remote);

            if (merged == null) { FinishOperation(true); return; }

            applying = true;
            try { LevelProgress.ApplySnapshot(merged, total); }
            finally { applying = false; }

            if ((remote != null && remote.IsFromNewerApp) || merged.IsFromNewerApp)
            {
                if (!newerAppLogged)
                {
                    newerAppLogged = true;
                    Debug.Log(LogTag + "Bulut kaydi daha yeni uygulama surumunden; yukleme yapilmiyor.");
                }
                FinishOperation(true);
                return;
            }

            byte[] bytes = merged.ToBytes();
            if (remote != null && remote.ToJson() == merged.ToJson())
            {
                FinishOperation(true); // bulut zaten guncel
                return;
            }

            var update = new SavedGameMetadataUpdate.Builder()
                .WithUpdatedDescription("ColorSort progress").Build();
            PlayGamesPlatform.Instance.SavedGame.CommitUpdate(metadata, update, bytes, OnCommitted);
        }
        catch (Exception e)
        {
            Debug.LogWarning(LogTag + "OnRead hatasi: " + e);
            FinishOperation(false);
        }
    }

    private void OnCommitted(SavedGameRequestStatus status, ISavedGameMetadata metadata)
    {
        if (status != SavedGameRequestStatus.Success)
            Debug.LogWarning(LogTag + "Kayit yazilamadi: " + status);
        FinishOperation(status == SavedGameRequestStatus.Success);
    }
#else
    private void RequestSync() { }
#endif
}
