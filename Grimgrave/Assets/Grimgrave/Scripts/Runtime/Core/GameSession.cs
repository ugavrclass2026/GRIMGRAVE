using UnityEngine.SceneManagement;

namespace Grimgrave.Core
{
    public enum PlayerRole
    {
        Commander,
        Trooper
    }

    /// <summary>
    /// Carries the chosen role between scenes and owns scene transitions.
    /// </summary>
    public static class GameSession
    {
        public const string MenuScene = "MainMenu";
        public const string GameScene = "Game";

        public static PlayerRole LocalRole { get; private set; } = PlayerRole.Trooper;

        public static void StartGame(PlayerRole role)
        {
            LocalRole = role;
            UnityEngine.Time.timeScale = 1f;
            SceneManager.LoadScene(GameScene);
        }

        public static void Retry() => StartGame(LocalRole);

        public static void ReturnToMenu()
        {
            UnityEngine.Time.timeScale = 1f;
            SceneManager.LoadScene(MenuScene);
        }
    }
}
