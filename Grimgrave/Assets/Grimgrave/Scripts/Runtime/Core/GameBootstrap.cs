using Grimgrave.AI;
using Grimgrave.Combat;
using Grimgrave.Commander;
using Grimgrave.Enemies;
using Grimgrave.FieldEvents;
using Grimgrave.Net;
using Grimgrave.Towers;
using Grimgrave.Trooper;
using Grimgrave.Waves;
using Grimgrave.World;
using UnityEngine;
using UnityEngine.AI;

namespace Grimgrave.Core
{
    /// <summary>
    /// Starts a match: creates the simulation managers, reads the scene's baked layout, and sets up the local
    /// player's role with an AI companion filling the other one.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private GameDatabase database;
        [Tooltip("The scene's editable scenery and gameplay markers.")]
        [SerializeField] private SceneLayout layout;

        private NavMeshDataInstance navMesh;

        private void Awake()
        {
            Game.Initialize(database);
            Time.timeScale = 1f;

            var systems = new GameObject("Game Systems");
            var manager = systems.AddComponent<GameManager>();
            var economy = systems.AddComponent<Economy>();
            var enemies = systems.AddComponent<EnemyManager>();
            var towers = systems.AddComponent<TowerManager>();
            var waves = systems.AddComponent<WaveDirector>();
            var events = systems.AddComponent<EventDirector>();
            var pings = systems.AddComponent<PingSystem>();
            Game.Register(manager, economy, enemies, towers, waves, events, pings);

            if (layout == null)
            {
                Debug.LogWarning("[Grimgrave] Game scene has no baked layout; generating one. Use Grimgrave > Rebuild Scenes.");
                layout = SceneComposer.ComposeGameScene();
            }
            FieldLayout.Apply(layout);
            bool playingTrooper = Game.LocalRole == PlayerRole.Trooper;
            if (layout.FieldScenery != null) layout.FieldScenery.SetActive(playingTrooper);
            if (layout.StrategyRoom != null) layout.StrategyRoom.SetActive(!playingTrooper);

            BuildNavMesh();
            towers.Initialize(FieldLayout.Ruins);

            var trooper = new GameObject("Trooper").AddComponent<TrooperUnit>();
            Game.RegisterTrooper(trooper);

            if (playingTrooper)
            {
                EnvironmentController.Create(EnvironmentController.Mood.Graveyard);
                foreach (var site in towers.Sites)
                    site.gameObject.AddComponent<TowerSiteVisual>().Initialize(site);
                PlayerTrooperController.Create(trooper);
                // Online, the Commander is the other player; this machine hosts the match for them.
                if (NetSession.InMatch) systems.AddComponent<HostSync>();
                else systems.AddComponent<AICommander>();
            }
            else
            {
                EnvironmentController.Create(EnvironmentController.Mood.StrategyRoom);
                // Online, the Trooper is the other player; this machine mirrors the host's game.
                if (NetSession.InMatch) systems.AddComponent<ReplicaSync>().Initialize(RemoteTrooperBody.Create(trooper));
                else AITrooper.Create(trooper);
                CommanderController.Create(layout);
            }
        }

        /// <summary>The flat field as a navmesh; towers and walls carve it so juggernauts path around them.</summary>
        private void BuildNavMesh()
        {
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.9f;
            settings.agentHeight = 3f;
            float extent = FieldLayout.ForestOuter;
            var source = new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box,
                size = new Vector3(extent * 2f, 0.2f, extent * 2f),
                transform = Matrix4x4.Translate(Vector3.down * 0.1f),
                area = 0
            };
            var bounds = new Bounds(Vector3.zero, new Vector3(extent * 2f + 4f, 6f, extent * 2f + 4f));
            var data = NavMeshBuilder.BuildNavMeshData(settings, new System.Collections.Generic.List<NavMeshBuildSource> { source },
                bounds, Vector3.zero, Quaternion.identity);
            navMesh = NavMesh.AddNavMeshData(data);
        }

        private void OnDestroy()
        {
            if (navMesh.valid) NavMesh.RemoveNavMeshData(navMesh);
            CombatQueries.ClearRegistry();
            Projectile.ResetPool();
            Game.Clear();
            Time.timeScale = 1f;
        }
    }
}
