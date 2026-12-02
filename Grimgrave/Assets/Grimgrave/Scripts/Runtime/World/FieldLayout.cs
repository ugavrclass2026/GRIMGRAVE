using UnityEngine;

namespace Grimgrave.World
{
    /// <summary>
    /// Fixed geometry of the battlefield. The field is a square centred on the origin with the
    /// central tower at its heart and forest on every side.
    /// </summary>
    public static class FieldLayout
    {
        /// <summary>Half the side length of the open, playable square.</summary>
        public const float HalfSize = 30f;
        /// <summary>Distance from the centre at which enemies leave the treeline.</summary>
        public const float SpawnDistance = 33f;
        public const float ForestInner = 31.5f;
        public const float ForestOuter = 62f;

        /// <summary>Distance between the centre and the strategy room, far enough that field sounds never reach it.</summary>
        public static readonly Vector3 StrategyRoomPosition = new Vector3(600f, 0f, 0f);

        public static readonly Vector3 TrooperSpawn = new Vector3(0f, 0f, 8.5f);

        private const int InnerRingCount = 5;
        private const float InnerRingRadius = 11f;
        private const float OuterRingRadius = 21.5f;

        /// <summary>Starting positions of the ten ruined buildings.</summary>
        public static Vector3[] RuinPositions()
        {
            var positions = new Vector3[InnerRingCount * 2];
            for (int i = 0; i < InnerRingCount; i++)
            {
                float inner = (i * 72f + 18f) * Mathf.Deg2Rad;
                float outer = (i * 72f + 54f) * Mathf.Deg2Rad;
                positions[i] = new Vector3(Mathf.Cos(inner), 0f, Mathf.Sin(inner)) * InnerRingRadius;
                positions[i + InnerRingCount] = new Vector3(Mathf.Cos(outer), 0f, Mathf.Sin(outer)) * OuterRingRadius;
            }
            return positions;
        }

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
