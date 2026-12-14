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

    private bool awaitingResetConfirm;

    private void OnEnable()
    {
        awaitingResetConfirm = false;
        Refresh();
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

    private void Refresh()
    {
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
