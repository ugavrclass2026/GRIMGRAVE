using System.Collections.Generic;
using UnityEngine;

namespace Grimgrave.World
{
    /// <summary>
    /// Geometry of the battlefield. The field is a square centred on the origin with the central tower at its
    /// heart and forest on every side. Its size is fixed in code because spawning and pathfinding depend on it;
    /// the ruins, trooper spawn, armory rack and commander's seat come from markers in the Game scene.
    /// </summary>
    public static class FieldLayout
    {
        /// <summary>Half the side length of the open, playable square.</summary>
        public const float HalfSize = 30f;
        /// <summary>Distance from the centre at which enemies leave the treeline.</summary>
        public const float SpawnDistance = 33f;
        public const float ForestInner = 31.5f;
        public const float ForestOuter = 62f;

        private const int InnerRingCount = 5;
        private const float InnerRingRadius = 11f;
        private const float OuterRingRadius = 21.5f;

        /// <summary>Where the strategy room is built, far enough away that field sounds never reach it.</summary>
        public static readonly Vector3 DefaultStrategyRoomPosition = new Vector3(600f, 0f, 0f);
        public static readonly Pose DefaultTrooperSpawn = new Pose(new Vector3(0f, 0f, 8.5f), Quaternion.Euler(0f, 180f, 0f));
        public static readonly Pose DefaultArmory = new Pose(new Vector3(0f, 0f, 5.6f), Quaternion.identity);
        public static readonly Pose DefaultCommanderSeat = new Pose(DefaultStrategyRoomPosition + new Vector3(0f, 0f, -0.8f), Quaternion.identity);

        private static Pose[] ruins;

        public static Vector3 StrategyRoomPosition { get; private set; } = DefaultStrategyRoomPosition;
        public static Pose TrooperSpawn { get; private set; } = DefaultTrooperSpawn;
        /// <summary>The weapon rack at the chapel door.</summary>
        public static Pose Armory { get; private set; } = DefaultArmory;
        public static Pose CommanderSeat { get; private set; } = DefaultCommanderSeat;
        /// <summary>Starting positions of the ten ruined buildings.</summary>
        public static IReadOnlyList<Pose> Ruins => ruins ??= DefaultRuins();

        /// <summary>The original arrangement: two staggered rings of five ruins, each facing the chapel.</summary>
        public static Pose[] DefaultRuins()
        {
            var poses = new Pose[InnerRingCount * 2];
            for (int i = 0; i < InnerRingCount; i++)
            {
                float inner = (i * 72f + 18f) * Mathf.Deg2Rad;
                float outer = (i * 72f + 54f) * Mathf.Deg2Rad;
                poses[i] = FacingCentre(new Vector3(Mathf.Cos(inner), 0f, Mathf.Sin(inner)) * InnerRingRadius);
                poses[i + InnerRingCount] = FacingCentre(new Vector3(Mathf.Cos(outer), 0f, Mathf.Sin(outer)) * OuterRingRadius);
            }
            return poses;
        }

        private static Pose FacingCentre(Vector3 position) => new Pose(position, Quaternion.LookRotation(-position));

        /// <summary>Reads the gameplay markers placed in the Game scene.</summary>
        public static void Apply(SceneLayout layout)
        {
            ResetToDefaults();
            if (layout == null) return;
            if (layout.TrooperSpawn != null) TrooperSpawn = FlatPose(layout.TrooperSpawn);
            if (layout.Armory != null) Armory = FlatPose(layout.Armory);
            if (layout.CommanderSeat != null) CommanderSeat = new Pose(layout.CommanderSeat.position, YawOnly(layout.CommanderSeat.rotation));
            if (layout.StrategyRoom != null) StrategyRoomPosition = layout.StrategyRoom.transform.position;
            if (layout.Ruins != null && layout.Ruins.Length > 0)
            {
                var poses = new List<Pose>();
                foreach (var marker in layout.Ruins)
                    if (marker != null) poses.Add(FlatPose(marker));
                ruins = poses.ToArray();
            }
        }

        public static void ResetToDefaults()
        {
            StrategyRoomPosition = DefaultStrategyRoomPosition;
            TrooperSpawn = DefaultTrooperSpawn;
            Armory = DefaultArmory;
            CommanderSeat = DefaultCommanderSeat;
            ruins = null;
        }

        private static Pose FlatPose(Transform marker) => new Pose(Flatten(marker.position), YawOnly(marker.rotation));

        private static Quaternion YawOnly(Quaternion rotation) => Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);

        public static bool IsInside(Vector3 position, float margin = 0f)
        {
            float limit = HalfSize - margin;
            return Mathf.Abs(position.x) <= limit && Mathf.Abs(position.z) <= limit;
        }

        public static Vector3 Clamp(Vector3 position, float margin = 0f)
        {
            float limit = HalfSize - margin;
            return new Vector3(Mathf.Clamp(position.x, -limit, limit), 0f, Mathf.Clamp(position.z, -limit, limit));
        }

        /// <summary>A point on the treeline of the given side (0..3) at a normalized offset (-1..1).</summary>
        public static Vector3 EdgePoint(int side, float offset)
        {
            float along = offset * (HalfSize - 4f);
            switch (side % 4)
            {
                case 0: return new Vector3(along, 0f, SpawnDistance);
                case 1: return new Vector3(SpawnDistance, 0f, along);
                case 2: return new Vector3(along, 0f, -SpawnDistance);
                default: return new Vector3(-SpawnDistance, 0f, along);
            }
        }

        public static Vector3 Flatten(Vector3 v) => new Vector3(v.x, 0f, v.z);

        public static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
