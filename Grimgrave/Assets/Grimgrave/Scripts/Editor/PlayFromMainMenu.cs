using UnityEditor;
using UnityEditor.SceneManagement;

namespace Grimgrave.EditorTools
{
    /// <summary>
    /// Makes the Play button always start from the main menu, whichever scene is open for editing,
    /// just as the built game does. Toggle it from the Grimgrave menu.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayFromMainMenu
    {
        private const string MenuPath = "Grimgrave/Play From Main Menu";
        private const string PrefKey = "Grimgrave.PlayFromMainMenu";
        public const string MenuScenePath = "Assets/Grimgrave/Scenes/MainMenu.unity";

        static PlayFromMainMenu()
        {
            EditorApplication.delayCall += Apply;
        }

        private static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        [MenuItem(MenuPath, priority = 40)]
        private static void Toggle()
        {
            Enabled = !Enabled;
            Apply();
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        public static void Apply()
        {
            EditorSceneManager.playModeStartScene = Enabled ? AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath) : null;
        }
    }
}
