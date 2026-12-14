using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SettingsPanelUI : MonoBehaviour
{
    private static readonly Color OnBg = new Color(0.110f, 0.106f, 0.094f, 1f);     // #1C1B18
    private static readonly Color OffBg = new Color(0.929f, 0.906f, 0.863f, 1f);    // #EDE7DC
    private static readonly Color DangerBg = new Color(0.769f, 0.365f, 0.278f, 1f); // #C45D47
    private static readonly Color Paper = new Color(0.988f, 0.976f, 0.957f, 1f);    // #FCF9F4

    [SerializeField] private Image _soundBg;
    [SerializeField] private TMP_Text _soundText;
    [SerializeField] private Image _hapticsBg;
    [SerializeField] private TMP_Text _hapticsText;
    [SerializeField] private Image _resetBg;
    [SerializeField] private TMP_Text _resetText;
    [SerializeField] private MainMenuController _menuController;
    [SerializeField] private Button _playGamesButton;
    [SerializeField] private TMP_Text _playGamesStatusText;
    [SerializeField] private Button _privacyButton;

    private bool awaitingResetConfirm;

    private void OnEnable()
    {
        awaitingResetConfirm = false;
        PlayGamesService.StatusChanged += RefreshPlayGames;
        AdConsentService.StateChanged += RefreshPrivacy;
        Refresh();
    }

    private void OnDisable()
    {
        PlayGamesService.StatusChanged -= RefreshPlayGames;
        AdConsentService.StateChanged -= RefreshPrivacy;
    }

    public void ToggleSound()
    {
        GameSettings.SoundEnabled = !GameSettings.SoundEnabled;
        Refresh();
        if (GameSettings.SoundEnabled) SoundFeedback.PlayPickup();
    }

    public void ToggleHaptics()
    {
        GameSettings.HapticsEnabled = !GameSettings.HapticsEnabled;
        Refresh();
        SoundFeedback.TriggerHaptic();
    }

    /// <summary>Android Geri tuşu: açık reset onayı varsa iptal eder. true = tuş tüketildi.</summary>
    public bool TryHandleBack()
    {
        if (!awaitingResetConfirm) return false;
        awaitingResetConfirm = false;
        Refresh();
        return true;
    }

    public void ClickedResetProgress()
    {
        if (!awaitingResetConfirm)
        {
            awaitingResetConfirm = true;
            Refresh();
            return;
        }

        LevelProgress.ResetAll();
        awaitingResetConfirm = false;
        Refresh();
        if (_menuController != null) _menuController.RefreshUI();
        SoundFeedback.PlaySwap();
    }

    public void ClickedPlayGamesSignIn()
    {
        var service = PlayGamesService.Instance;
        if (service != null) service.ManualSignIn();
    }

    public void ClickedPrivacyOptions()
    {
        AdConsentService.Instance?.ShowPrivacyOptionsForm(RefreshPrivacy);
    }

    private void RefreshPrivacy()
    {
        if (this == null || _privacyButton == null) return;
        var consent = AdConsentService.Instance;
        _privacyButton.gameObject.SetActive(consent != null && consent.PrivacyOptionsRequired);
    }

    private void RefreshPlayGames()
    {
        var service = PlayGamesService.Instance;
        var status = service != null ? service.Status : PlayGamesService.CloudStatus.Unavailable;

        if (_playGamesButton != null)
            _playGamesButton.gameObject.SetActive(status == PlayGamesService.CloudStatus.SignedOut);

        if (_playGamesStatusText != null)
        {
            bool show = status == PlayGamesService.CloudStatus.SignedIn
                || status == PlayGamesService.CloudStatus.SigningIn;
            _playGamesStatusText.gameObject.SetActive(show);
            if (show)
                _playGamesStatusText.text = status == PlayGamesService.CloudStatus.SignedIn
                    ? "GOOGLE PLAY: CONNECTED"
                    : "GOOGLE PLAY: CONNECTING...";
        }
    }

    private void Refresh()
    {
        RefreshPlayGames();
        RefreshPrivacy();

        ApplyToggle(_soundBg, _soundText, "SOUND", GameSettings.SoundEnabled);
        ApplyToggle(_hapticsBg, _hapticsText, "HAPTICS", GameSettings.HapticsEnabled);

        if (_resetBg != null) _resetBg.color = awaitingResetConfirm ? DangerBg : OffBg;
        if (_resetText != null)
        {
            _resetText.text = awaitingResetConfirm ? "TAP AGAIN TO RESET" : "RESET PROGRESS";
            _resetText.color = awaitingResetConfirm ? Paper : DangerBg;
        }
    }

    private static void ApplyToggle(Image bg, TMP_Text label, string prefix, bool enabled)
    {
        if (bg != null) bg.color = enabled ? OnBg : OffBg;
        if (label != null)
        {
            label.text = $"{prefix}: {(enabled ? "ON" : "OFF")}";
            label.color = enabled ? Paper : OnBg;
        }
    }
}
