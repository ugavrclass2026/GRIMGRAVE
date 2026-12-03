using Grimgrave.Commander;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.World
{
    /// <summary>
    /// Assembles the contents of the game's scenes. The editor's scene baker calls these once and saves the
    /// result so it can be edited by hand; the bootstraps only call them as a fallback if a scene is missing them.
    /// </summary>
    public static class SceneComposer
    {
        public static SceneLayout ComposeGameScene()
        {
            var root = new GameObject("Layout");
            var layout = root.AddComponent<SceneLayout>();

            var field = FieldBuilder.Build(root.transform);

            var markers = VisualFactory.CreateEmpty("Gameplay Markers", root.transform).transform;
            var ruinRoot = VisualFactory.CreateEmpty("Ruins", markers).transform;
            var ruinPoses = FieldLayout.DefaultRuins();
            var ruins = new Transform[ruinPoses.Length];
            for (int i = 0; i < ruinPoses.Length; i++)
                ruins[i] = LayoutMarker.Create(ruinRoot, $"Ruin {i + 1}", MarkerKind.Ruin, ruinPoses[i], i).transform;
            var spawn = LayoutMarker.Create(markers, "Trooper Spawn", MarkerKind.TrooperSpawn, FieldLayout.DefaultTrooperSpawn).transform;
            var armory = LayoutMarker.Create(markers, "Armory Rack", MarkerKind.Armory, FieldLayout.DefaultArmory).transform;

            var room = StrategyRoomBuilder.Build(root.transform, FieldLayout.DefaultStrategyRoomPosition, out var hearth);
            var table = WarTable.Build(room.transform);
            table.transform.localPosition = new Vector3(0f, 0f, 0.1f);
            var seat = LayoutMarker.Create(room.transform, "Commander Seat", MarkerKind.CommanderSeat, FieldLayout.DefaultCommanderSeat).transform;

            layout.Assign(field, room, table, hearth, ruins, spawn, armory, seat);
            return layout;
        }

        public static GameObject ComposeMenuScene() => MenuSceneryBuilder.Build(null);
    }

    /// <summary>The title screen's churchyard: graves, trees, the chapel in the distance and two lanterns.</summary>
    public static class MenuSceneryBuilder
    {
        public static GameObject Build(Transform parent)
        {
            var root = VisualFactory.CreateEmpty("Churchyard", parent);
            var t = root.transform;
            var random = new System.Random(9);

            var ground = new MeshBuilder();
            ground.Disc(Vector3.zero, 40f, 48, Palette.Grass * 0.8f);
            ground.Disc(Vector3.up * 0.01f, 2.2f, 24, Palette.Dirt);
            VisualFactory.CreateMesh("Ground", ground.Build("Menu Ground"), t);

            var graves = VisualFactory.CreateEmpty("Graves", t).transform;
            for (int i = 0; i < 14; i++)
            {
                float angle = (i * 26f + 100f) * Mathf.Deg2Rad;
                float distance = 4f + (float)random.NextDouble() * 6f;
                var p = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
                if (p.z < 1.5f) continue;
                var grave = VisualFactory.CreateMesh("Grave", ModelLibrary.Tombstone(i % ModelLibrary.TombstoneVariants), graves);
                grave.transform.SetPositionAndRotation(p,
                    Quaternion.Euler((float)random.NextDouble() * 10f - 5f, 180f + (float)random.NextDouble() * 30f - 15f, 0f));
            }

            var trees = VisualFactory.CreateEmpty("Trees", t).transform;
            for (int i = 0; i < 40; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float distance = 13f + (float)random.NextDouble() * 18f;
                var tree = VisualFactory.CreateMesh(i % 2 == 0 ? "Pine" : "Dead Tree", ModelLibrary.Tree(i % ModelLibrary.TreeVariants), trees);
                tree.transform.SetPositionAndRotation(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance, Quaternion.Euler(0f, i * 37f, 0f));
            }

            var chapel = VisualFactory.CreateMesh("Chapel", ModelLibrary.CentralTower(), t);
            chapel.transform.SetPositionAndRotation(new Vector3(-9f, 0f, 22f), Quaternion.Euler(0f, 160f, 0f));

            foreach (float x in new[] { 1.6f, -1.6f })
            {
                var post = VisualFactory.CreateMesh("Lantern Post", ModelLibrary.LanternPost(), t);
                post.transform.SetPositionAndRotation(new Vector3(x, 0f, 1.8f), Quaternion.Euler(0f, x > 0f ? 200f : 160f, 0f));
                var light = new GameObject("Lantern Light").AddComponent<Light>();
                light.transform.SetParent(post.transform, false);
                light.transform.localPosition = new Vector3(0f, 2.3f, 0.45f);
                light.type = LightType.Point;
                light.color = Palette.Candle;
                light.range = 6f;
                light.intensity = 1.8f;
                light.gameObject.AddComponent<LightFlicker>();
            }

            var atmosphere = VisualFactory.CreateEmpty("Atmosphere", t).transform;
            Effects.CreateAttached(EffectKind.GroundFog, atmosphere, Vector3.up * 0.3f, 0);
            Effects.CreateAttached(EffectKind.Fireflies, atmosphere, Vector3.up * 1.5f, 0);
            return root;
        }
    }
}
