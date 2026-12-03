using System.Collections.Generic;
using Grimgrave.Combat;
using Grimgrave.Core;
using Grimgrave.Visuals;
using Grimgrave.World;
using UnityEngine;
using UnityEngine.AI;

namespace Grimgrave.Towers
{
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
