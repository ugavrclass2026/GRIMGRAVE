using Grimgrave.Audio;
using Grimgrave.UI;
using Grimgrave.World;
using Grimgrave.XR;
using UnityEngine;

namespace Grimgrave.Core
{
    /// <summary>
    /// The title scene: a misty churchyard (baked into the scene, editable by hand) with the role choice floating
    /// before the player.
    /// </summary>
    public sealed class MenuBootstrap : MonoBehaviour
    {
        [SerializeField] private GameDatabase database;
        [Tooltip("The churchyard scenery baked into this scene.")]
        [SerializeField] private GameObject scenery;

        private XRRig rig;
        private MainMenu menu;
        private bool placed;

        private void Awake()
        {
            Game.Initialize(database);
            Time.timeScale = 1f;
            EnvironmentController.Create(EnvironmentController.Mood.Menu);
            if (scenery == null)
            {
                Debug.LogWarning("[Grimgrave] Main menu has no baked scenery; generating it. Use Grimgrave > Rebuild Scenes.");
                scenery = SceneComposer.ComposeMenuScene();
            }

            rig = XRRig.Create("Menu Rig", Vector3.zero, 0f, ~((1 << Layers.Commander) | (1 << Layers.Interactable)), false);
            UIPointer.Attach(rig.Left, 1 << Layers.UI).AlwaysVisible = true;
            UIPointer.Attach(rig.Right, 1 << Layers.UI).AlwaysVisible = true;

            var settings = SettingsMenu.Create(rig, new SettingsMenu.Options { InGame = false, Role = null });
            var anchor = new GameObject("Menu Anchor").transform;
            anchor.SetPositionAndRotation(new Vector3(0f, 1.3f, 1.1f), Quaternion.identity);
            menu = MainMenu.Create(anchor, settings);
            settings.OpenChanged += open => menu.gameObject.SetActive(!open);

            SoundPlayer.CreateLoop(SoundId.Wind, rig.Head, 0.4f, 1f, 1f, false).Play();
            rig.gameObject.AddComponent<Soundscape>();
        }

        private void Update()
        {
            // Once tracking settles, float the menu at a comfortable height in front of the player.
            if (placed || Time.timeSinceLevelLoad < 0.5f) return;
            placed = true;
            MenuPlacement.InFrontOf(menu.transform, rig, 1.1f, 0.1f);
        }
    }
}
