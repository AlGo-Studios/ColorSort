using UnityEngine.SceneManagement;

public static class SceneLoader
{
    public const int Menu = 0;
    public const int Gameplay = 1;

    public static void LoadMenu() => SceneManager.LoadScene(Menu);

    public static void LoadGameplay() => SceneManager.LoadScene(Gameplay);
}
