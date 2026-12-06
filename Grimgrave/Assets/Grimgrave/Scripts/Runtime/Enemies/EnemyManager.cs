using System;
using System.Collections.Generic;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.Enemies
{
    public enum TargetPriority
    {
        Closest,
        /// <summary>The enemy nearest the central tower: the most urgent threat.</summary>
        MostAdvanced,
        HighestHealth
    }

    /// <summary>
    /// Spawns enemies, keeps the live roster and answers spatial queries with a uniform grid.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class EnemyManager : MonoBehaviour
    {
        private const float CellSize = 4f;
        private const float SeparationStrength = 2.2f;

        private readonly List<Enemy> alive = new List<Enemy>();
        private readonly Dictionary<long, List<Enemy>> grid = new Dictionary<long, List<Enemy>>();
        private readonly Stack<List<Enemy>> cellPool = new Stack<List<Enemy>>();
        private readonly List<Enemy> queryBuffer = new List<Enemy>();
        private Transform root;

        public IReadOnlyList<Enemy> Alive => alive;
        public int AliveCount => alive.Count;

        public event Action<Enemy> Spawned;
        public event Action<Enemy> Died;

        private void Awake()
        {
            root = new GameObject("Enemies").transform;
        }

        private int nextNetId = 1;

        /// <summary>Online Commander only: creates a puppet of an enemy that exists on the host.</summary>
        public Enemy SpawnReplica(EnemyDefinition definition, int netId, Vector3 position, float yaw)
        {
            var go = new GameObject(definition.displayName) { layer = Layers.Field };
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var enemy = go.AddComponent<Enemy>();
            enemy.InitializeReplica(definition, netId);
            enemy.Died += HandleDeath;
            alive.Add(enemy);
            Spawned?.Invoke(enemy);
            return enemy;
        }

        public Enemy Spawn(EnemyDefinition definition, Vector3 position, float healthScale)
        {
            var go = new GameObject(definition.displayName) { layer = Layers.Field };
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(position.x, definition.hoverHeight, position.z);
            go.transform.rotation = Quaternion.LookRotation(-new Vector3(position.x, 0f, position.z));

            var enemy = go.AddComponent<Enemy>();
            enemy.Initialize(definition, healthScale);
            enemy.NetId = nextNetId++;
            if (Game.LocalRole == PlayerRole.Trooper)
                go.AddComponent<EnemyVisual>().Build(enemy);

            enemy.Died += HandleDeath;
            alive.Add(enemy);
            Spawned?.Invoke(enemy);
            return enemy;
        }

        private void HandleDeath(Enemy enemy)
        {
            alive.Remove(enemy);
            Game.Manager.RegisterKill(enemy.Definition);
            Died?.Invoke(enemy);
        }

        private void Update()
        {
            RebuildGrid();
        }

        // ---- Spatial queries --------------------------------------------------------------------

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        private void RebuildGrid()
        {
            foreach (var cell in grid.Values)
            {
                cell.Clear();
                cellPool.Push(cell);
            }
            grid.Clear();

            foreach (var enemy in alive)
            {
                Vector3 p = enemy.transform.position;
                long key = Key(Mathf.FloorToInt(p.x / CellSize), Mathf.FloorToInt(p.z / CellSize));
                if (!grid.TryGetValue(key, out var cell))
                {
                    cell = cellPool.Count > 0 ? cellPool.Pop() : new List<Enemy>();
                    grid[key] = cell;
                }
                cell.Add(enemy);
            }
        }

        /// <summary>Adds every live enemy whose ground position lies within <paramref name="radius"/> (flat distance).</summary>
        public void QueryRadius(Vector3 center, float radius, List<Enemy> results)
        {
            int minX = Mathf.FloorToInt((center.x - radius) / CellSize), maxX = Mathf.FloorToInt((center.x + radius) / CellSize);
            int minZ = Mathf.FloorToInt((center.z - radius) / CellSize), maxZ = Mathf.FloorToInt((center.z + radius) / CellSize);
            float radiusSq = radius * radius;
            for (int x = minX; x <= maxX; x++)
            for (int z = minZ; z <= maxZ; z++)
            {
                if (!grid.TryGetValue(Key(x, z), out var cell)) continue;
                foreach (var enemy in cell)
                {
                    if (!enemy.IsAlive) continue;
                    Vector3 p = enemy.transform.position;
                    float dx = p.x - center.x, dz = p.z - center.z;
                    if (dx * dx + dz * dz <= radiusSq) results.Add(enemy);
                }
            }
        }

        public Enemy FindTarget(Vector3 center, float radius, TargetPriority priority, Predicate<Enemy> filter = null)
        {
            queryBuffer.Clear();
            QueryRadius(center, radius, queryBuffer);
            Enemy best = null;
            float bestScore = float.MaxValue;
            foreach (var enemy in queryBuffer)
            {
                if (filter != null && !filter(enemy)) continue;
                float score;
                switch (priority)
                {
                    case TargetPriority.MostAdvanced: score = enemy.DistanceToCore; break;
                    case TargetPriority.HighestHealth: score = -enemy.Health.Current; break;
                    default: score = (enemy.transform.position - center).sqrMagnitude; break;
                }
                if (score < bestScore)
                {
                    bestScore = score;
                    best = enemy;
                }
            }
            return best;
        }

        /// <summary>A push away from crowded neighbours so groups spread into a mob instead of a single file.</summary>
        public Vector3 Separation(Enemy enemy)
        {
            queryBuffer.Clear();
            float radius = enemy.Definition.bodyRadius * 2.5f;
            Vector3 position = enemy.GroundPosition;
            QueryRadius(position, radius + 1f, queryBuffer);
            Vector3 push = Vector3.zero;
            foreach (var other in queryBuffer)
            {
                if (other == enemy || other.IsFlying != enemy.IsFlying) continue;
                Vector3 away = position - other.GroundPosition;
                float distance = away.magnitude;
                float minimum = enemy.Definition.bodyRadius + other.Definition.bodyRadius;
                if (distance >= minimum || distance < 0.0001f) continue;
                push += away / distance * (minimum - distance);
            }
            return push * SeparationStrength;
        }

        public void ClearAll()
        {
            foreach (var enemy in alive)
                if (enemy != null) Destroy(enemy.gameObject);
            alive.Clear();
        }
    }
}
