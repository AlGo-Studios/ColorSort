using UnityEngine;

/// <summary>
/// Android Geri tuşu (Input.GetKeyDown(Escape)) yönlendiricisi. Sahne başına bir tane; menüde MainMenuController,
/// oyunda GameManager'ın TryHandleBack'ine iletir.
/// </summary>
public class BackButtonRouter : MonoBehaviour
{
    [SerializeField] private MainMenuController _menu;
    [SerializeField] private GameManager _game;

    // Statik: sahnede yanlışlıkla iki yönlendirici olsa da tek basış bir kez işlenir.
    private static int lastHandledFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => lastHandledFrame = -1;

    private void Awake()
    {
        if (_menu == null) _menu = FindAnyObjectByType<MainMenuController>();
        if (_game == null) _game = FindAnyObjectByType<GameManager>();
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        if (lastHandledFrame == Time.frameCount) return; // aynı karede ikinci basış
        lastHandledFrame = Time.frameCount;

        if (_game != null) _game.TryHandleBack();
        else if (_menu != null) _menu.TryHandleBack();
    }
}
