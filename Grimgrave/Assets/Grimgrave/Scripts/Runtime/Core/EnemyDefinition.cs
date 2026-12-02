using UnityEngine;

namespace Grimgrave.Core
{
    public enum EnemyType
    {
        Shambler,
        GigaShambler,
        Wraith,
        Hollow,
        Spider,
        Gargoyle
    }

    public enum EnemyBehaviour
    {
        /// <summary>Walks at the central tower, distracted by towers or the trooper in close range.</summary>
        SeekCore,
        /// <summary>Walks at the central tower, never distracted, paths around walls.</summary>
        Juggernaut,
        /// <summary>Hunts the trooper, then the nearest building while the trooper is dead.</summary>
        HuntTrooper,
        /// <summary>Hunts the nearest defensive tower.</summary>
        HuntTowers
    }

    [CreateAssetMenu(menuName = "Grimgrave/Enemy Definition")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        public EnemyType type;
        public string displayName;

        [Header("Stats")]
        public float speed = 1.6f;
        public float health = 80f;
        public float damage = 6f;
        [Tooltip("Seconds between attacks.")]
        public float attackInterval = 1.2f;
        [Tooltip("Reach beyond the target's radius.")]
        public float attackRange = 0.9f;
        [Tooltip("How many enemies spawn together in one group.")]
        public int groupSize = 8;
        [Tooltip("Higher difficulty unlocks later and costs more of a wave's budget.")]
        public int difficulty = 1;
        [Range(0f, 0.95f), Tooltip("Fraction of physical and holy damage blocked.")]
        public float armor = 0.1f;

        [Header("Behaviour")]
        public EnemyBehaviour behaviour = EnemyBehaviour.SeekCore;
        [Tooltip("Flies over walls and cannot be tarred.")]
        public bool flying;
        [Tooltip("Attacks walls that block it. Juggernauts path around them instead.")]
        public bool breaksWalls = true;
        public float distractionRange = 3f;
        public float hoverHeight;

        [Header("Body")]
        public float bodyRadius = 0.4f;
        public float bodyHeight = 1.8f;
        [Tooltip("Gold-free score awarded on kill.")]
        public int scoreValue = 10;
    }
}
