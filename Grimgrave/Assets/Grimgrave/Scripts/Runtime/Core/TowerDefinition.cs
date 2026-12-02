using System;
using UnityEngine;

namespace Grimgrave.Core
{
    public enum TowerType
    {
        ArcherOutpost,
        WallOutpost,
        TarFlinger,
        Scorcher,
        GoldMine,
        Barrack,
        HolyFountain,
        Executor
    }

    public enum UpgradePath
    {
        None,
        A,
        B
    }

    [Serializable]
    public sealed class UpgradeDefinition
    {
        public string displayName;
        [TextArea] public string description;
    }

    [CreateAssetMenu(menuName = "Grimgrave/Tower Definition")]
    public sealed class TowerDefinition : ScriptableObject
    {
        public TowerType type;
        public string displayName;
        [TextArea] public string description;

        [Header("Stats")]
        public int cost = 100;
        public float range;
        public float damage;
        public float attacksPerSecond;
        public float maxHealth = 300f;
        public float footprintRadius = 1.6f;
        [Tooltip("Seconds of trooper presence needed to construct.")]
        public float buildTime = 6f;

        [Header("Upgrades")]
        public UpgradeDefinition upgradeA = new UpgradeDefinition();
        public UpgradeDefinition upgradeB = new UpgradeDefinition();

        [Header("Arsenal")]
        public bool grantsWeapon;
        public WeaponType weapon;

        public bool DealsDamage => damage > 0f;

        public UpgradeDefinition GetUpgrade(UpgradePath path) =>
            path == UpgradePath.A ? upgradeA : path == UpgradePath.B ? upgradeB : null;
    }
}
