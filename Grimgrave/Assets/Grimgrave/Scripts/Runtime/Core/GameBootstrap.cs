using Grimgrave.AI;
using Grimgrave.Combat;
using Grimgrave.Commander;
using Grimgrave.Enemies;
using Grimgrave.FieldEvents;
using Grimgrave.Towers;
using Grimgrave.Trooper;
using Grimgrave.Waves;
using Grimgrave.World;
using UnityEngine;
using UnityEngine.AI;

namespace Grimgrave.Core
{
    /// <summary>
    /// Builds a match from nothing: simulation managers, the battlefield, and the local player's role with an
    /// AI companion filling the other one.
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private GameDatabase database;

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

            BuildNavMesh();
            towers.Initialize(FieldLayout.RuinPositions());

            var trooper = new GameObject("Trooper").AddComponent<TrooperUnit>();
            Game.RegisterTrooper(trooper);

            if (Game.LocalRole == PlayerRole.Trooper)
            {
                EnvironmentController.Create(EnvironmentController.Mood.Graveyard);
                FieldBuilder.Build(transform);
                foreach (var site in towers.Sites)
                    site.gameObject.AddComponent<TowerSiteVisual>().Initialize(site);
                PlayerTrooperController.Create(trooper);
                systems.AddComponent<AICommander>();
            }
            else
            {
                EnvironmentController.Create(EnvironmentController.Mood.StrategyRoom);
                AITrooper.Create(trooper);
                CommanderController.Create();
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
