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

        public static void Retry()
        {
            // Online, both machines must restart together: the host picks a new seed and tells the partner.
            if (Net.NetSession.InMatch)
            {
                Net.NetSession.Instance.RequestRestart();
                return;
            }
            StartGame(LocalRole);
        }

        public static void ReturnToMenu()
        {
            if (Net.NetSession.Instance != null) Net.NetSession.Instance.LeaveMatch();
            UnityEngine.Time.timeScale = 1f;
            SceneManager.LoadScene(MenuScene);
        }
    }
}
