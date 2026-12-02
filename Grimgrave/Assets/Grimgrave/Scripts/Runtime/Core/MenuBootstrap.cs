using Grimgrave.Audio;
using Grimgrave.UI;
using Grimgrave.Visuals;
using Grimgrave.World;
using Grimgrave.XR;
using UnityEngine;

namespace Grimgrave.Core
{
    /// <summary>
    /// The title scene: a misty churchyard at the forest's edge with the role choice floating before the player.
    /// </summary>
    public sealed class MenuBootstrap : MonoBehaviour
    {
        [SerializeField] private GameDatabase database;

        private XRRig rig;
        private Transform anchor;
        private MainMenu menu;
        private bool placed;

        private void Awake()
        {
            Game.Initialize(database);
            Time.timeScale = 1f;
            EnvironmentController.Create(EnvironmentController.Mood.Menu);
            BuildScenery();

            rig = XRRig.Create("Menu Rig", Vector3.zero, 0f, ~((1 << Layers.Commander) | (1 << Layers.Interactable)), false);
            UIPointer.Attach(rig.Left, 1 << Layers.UI).AlwaysVisible = true;
            UIPointer.Attach(rig.Right, 1 << Layers.UI).AlwaysVisible = true;

            var settings = SettingsMenu.Create(rig, new SettingsMenu.Options { InGame = false, Role = null });
            anchor = new GameObject("Menu Anchor").transform;
            anchor.SetPositionAndRotation(new Vector3(0f, 1.3f, 1.1f), Quaternion.identity);
            menu = MainMenu.Create(anchor, settings);
            settings.OpenChanged += open => menu.gameObject.SetActive(!open);

            SoundPlayer.CreateLoop(SoundId.Wind, rig.Head, 0.4f, 1f, 1f, false).Play();
        }

        private void Update()
        {
            // Once tracking settles, float the menu at a comfortable height in front of the player.
            if (placed || Time.timeSinceLevelLoad < 0.5f) return;
            placed = true;
            MenuPlacement.InFrontOf(menu.transform, rig, 1.1f, 0.1f);
        }

        private void BuildScenery()
        {
            var root = new GameObject("Scenery").transform;
            var b = new MeshBuilder();
            var random = new System.Random(9);

            b.Disc(Vector3.zero, 40f, 48, Palette.Grass * 0.8f);
            b.Disc(Vector3.up * 0.01f, 2.2f, 24, Palette.Dirt);
            for (int i = 0; i < 14; i++)
            {
                float angle = (i * 26f + 100f) * Mathf.Deg2Rad;
                float distance = 4f + (float)random.NextDouble() * 6f;
                var p = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                if (p.z < 1.5f) continue;
                b.Append(ModelLibrary.Tombstone(i % ModelLibrary.TombstoneVariants),
                    Matrix4x4.TRS(p, Quaternion.Euler((float)random.NextDouble() * 10f - 5f, 180f + (float)random.NextDouble() * 30f - 15f, 0f), Vector3.one));
            }
            for (int i = 0; i < 40; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float distance = 13f + (float)random.NextDouble() * 18f;
                var p = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                b.Append(ModelLibrary.Tree(i % ModelLibrary.TreeVariants), Matrix4x4.TRS(p, Quaternion.Euler(0f, i * 37f, 0f), Vector3.one));
            }
            b.Append(ModelLibrary.CentralTower(), Matrix4x4.TRS(new Vector3(-9f, 0f, 22f), Quaternion.Euler(0f, 160f, 0f), Vector3.one));
            b.Append(ModelLibrary.LanternPost(), Matrix4x4.TRS(new Vector3(1.6f, 0f, 1.8f), Quaternion.Euler(0f, 200f, 0f), Vector3.one));
            b.Append(ModelLibrary.LanternPost(), Matrix4x4.TRS(new Vector3(-1.6f, 0f, 1.8f), Quaternion.Euler(0f, 160f, 0f), Vector3.one));
            VisualFactory.CreateMesh("Churchyard", b.Build("Menu Scenery"), root);

            foreach (float x in new[] { 1.6f, -1.6f })
            {
                var light = new GameObject("Lantern Light").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.position = new Vector3(x * 0.9f, 2.2f, 2.1f);
                light.type = LightType.Point;
                light.color = Palette.Candle;
                light.range = 6f;
                light.intensity = 1.8f;
                light.gameObject.AddComponent<LightFlicker>();
            }
            Effects.CreateAttached(EffectKind.GroundFog, root, Vector3.up * 0.3f, 0);
            Effects.CreateAttached(EffectKind.Fireflies, root, Vector3.up * 1.5f, 0);
        }
    }
}
