using System;
using System.Collections.Generic;
using Grimgrave.Combat;
using Grimgrave.Core;
using Grimgrave.Visuals;
using Grimgrave.World;
using UnityEngine;
using UnityEngine.AI;

namespace Grimgrave.Towers
{
    /// <summary>
    /// Links active wall outposts within range of each other into wall segments. Damage to any segment is
    /// split evenly across every outpost in its connected group.
    /// </summary>
    public sealed class WallNetwork : MonoBehaviour
    {
        public const float HalfThickness = 0.45f;

        private readonly List<WallSegment> segments = new List<WallSegment>();
        private bool dirty;

        public IReadOnlyList<WallSegment> Segments => segments;

        /// <summary>Raised after the walls are rebuilt.</summary>
        public event Action Rebuilt;

        public void MarkDirty() => dirty = true;

        private void LateUpdate()
        {
            if (!dirty) return;
            dirty = false;
            Rebuild();
        }

        private void Rebuild()
        {
            foreach (var segment in segments)
                Destroy(segment.gameObject);
            segments.Clear();

            var posts = new List<TowerSite>();
            foreach (var site in Game.Towers.Sites)
                if (site.IsActive && site.Definition.type == TowerType.WallOutpost)
                    posts.Add(site);

            // Union-find over the outposts to group connected walls.
            var parent = new int[posts.Count];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int i) => parent[i] == i ? i : parent[i] = Find(parent[i]);

            var links = new List<(int, int)>();
            for (int i = 0; i < posts.Count; i++)
            for (int j = i + 1; j < posts.Count; j++)
            {
                float reach = Mathf.Max(posts[i].Behaviour.Range, posts[j].Behaviour.Range);
                if (FieldLayout.FlatDistance(posts[i].Position, posts[j].Position) > reach) continue;
                links.Add((i, j));
                parent[Find(i)] = Find(j);
            }

            var groups = new Dictionary<int, List<TowerSite>>();
            for (int i = 0; i < posts.Count; i++)
            {
                int root = Find(i);
                if (!groups.TryGetValue(root, out var group)) groups[root] = group = new List<TowerSite>();
                group.Add(posts[i]);
            }

            foreach (var (i, j) in links)
            {
                var go = new GameObject("Wall Segment") { layer = Layers.Field };
                go.transform.SetParent(transform, false);
                var segment = go.AddComponent<WallSegment>();
                segment.Initialize(posts[i], posts[j], groups[Find(i)]);
                segments.Add(segment);
            }

            Rebuilt?.Invoke();
        }

        /// <summary>The wall a ground body would cross moving from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public WallSegment FindBlocking(Vector3 from, Vector3 to, float bodyRadius)
        {
            float clearance = HalfThickness + bodyRadius;
            foreach (var segment in segments)
            {
                if (!segment.IsTargetable) continue;
                float before = segment.DistanceTo(from);
                float after = segment.DistanceTo(to);
                if (after < clearance && after < before) return segment;
                if (SegmentsCross(from, to, segment.A.Position, segment.B.Position)) return segment;
            }
            return null;
        }

        public WallSegment Nearest(Vector3 position)
        {
            WallSegment best = null;
            float bestDistance = float.MaxValue;
            foreach (var segment in segments)
            {
                if (!segment.IsTargetable) continue;
                float distance = segment.DistanceTo(position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = segment;
                }
            }
            return best;
        }

        private static bool SegmentsCross(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            float Cross(Vector3 o, Vector3 p, Vector3 q) => (p.x - o.x) * (q.z - o.z) - (p.z - o.z) * (q.x - o.x);
            float d1 = Cross(c, d, a), d2 = Cross(c, d, b), d3 = Cross(a, b, c), d4 = Cross(a, b, d);
            return d1 * d2 < 0f && d3 * d4 < 0f;
        }
    }

    /// <summary>One wall between two outposts.</summary>
    public sealed class WallSegment : MonoBehaviour, IEnemyTarget
    {
        public TowerSite A { get; private set; }
        public TowerSite B { get; private set; }
        private List<TowerSite> group;

        public EnemyTargetKind Kind => EnemyTargetKind.Wall;
        public Vector3 Position => (A.Position + B.Position) * 0.5f;
        public float Radius => WallNetwork.HalfThickness;
        public bool IsTargetable => A != null && B != null && A.IsActive && B.IsActive;
        public bool IsAlive => IsTargetable;
        public float Length => FieldLayout.FlatDistance(A.Position, B.Position);

        public void Initialize(TowerSite a, TowerSite b, List<TowerSite> connectedGroup)
        {
            A = a;
            B = b;
            group = connectedGroup;

            Vector3 start = a.Position, end = b.Position;
            Vector3 direction = FieldLayout.Flatten(end - start);
            transform.position = start;
            transform.rotation = Quaternion.LookRotation(direction);

            var obstacle = gameObject.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.size = new Vector3(WallNetwork.HalfThickness * 2f + 0.4f, 3f, direction.magnitude);
            obstacle.center = new Vector3(0f, 1.5f, direction.magnitude * 0.5f);
            obstacle.carving = true;

            if (Game.LocalRole == PlayerRole.Trooper)
            {
                bool reinforced = a.Behaviour is WallOutpostBehaviour wa && wa.Reinforced || b.Behaviour is WallOutpostBehaviour wb && wb.Reinforced;
                var visual = VisualFactory.CreateMesh("Wall", ModelLibrary.WallSegment(direction.magnitude, reinforced), transform, null, Layers.Field);
                visual.transform.localScale = new Vector3(1f, 1f, direction.magnitude / Mathf.Max(0.5f, Mathf.Round(direction.magnitude * 4f) / 4f));
            }
        }

        public float DistanceTo(Vector3 point) =>
            FieldLayout.FlatDistance(point, CombatQueries.ClosestPointOnSegment(FieldLayout.Flatten(A.Position), FieldLayout.Flatten(B.Position), FieldLayout.Flatten(point)));

        public Vector3 GetAttackPoint(Vector3 attacker)
        {
            Vector3 closest = CombatQueries.ClosestPointOnSegment(FieldLayout.Flatten(A.Position), FieldLayout.Flatten(B.Position), FieldLayout.Flatten(attacker));
            Vector3 away = FieldLayout.Flatten(attacker - closest);
            return closest + (away.sqrMagnitude > 0.0001f ? away.normalized * WallNetwork.HalfThickness : Vector3.zero);
        }

        public void TakeDamage(in DamageInfo damage)
        {
            var standing = group.FindAll(site => site.IsActive);
            if (standing.Count == 0) return;
            var share = damage.WithAmount(damage.Amount / standing.Count);
            foreach (var site in standing)
                site.TakeDamage(share);
        }
    }
}
