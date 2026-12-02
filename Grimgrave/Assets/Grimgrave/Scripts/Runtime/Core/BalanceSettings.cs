using UnityEngine;

namespace Grimgrave.Core
{
    /// <summary>
    /// Every global tuning number in one asset.
    /// </summary>
    [CreateAssetMenu(menuName = "Grimgrave/Balance Settings")]
    public sealed class BalanceSettings : ScriptableObject
    {
        [Header("Economy")]
        public int startingGold = 200;
        public float passiveGoldPerSecond = 3f;
        public float goldMineBonusPerSecond = 2f;
        public float betterMiningBonusPerSecond = 2f;
        public int upgradeCost = 100;

        [Header("Waves")]
        public float firstWaveDelay = 30f;
        public float timeBetweenWaves = 20f;
        public float spawnInterval = 0.6f;
        public int maxAliveEnemies = 140;
        public float baseWaveBudget = 6f;
        public float waveBudgetLinear = 3f;
        public float waveBudgetQuadratic = 0.2f;
        public float groupCostPerDifficulty = 6f;
        public float healthScalePerWave = 0.06f;
        public float groupSizeScalePerWave = 0.04f;
        [Tooltip("Waves between each additional spawn point.")]
        public int wavesPerExtraSpawnPoint = 3;
        public int maxSpawnPoints = 4;

        [Header("Central tower")]
        public float coreHealth = 4000f;
        public float coreRadius = 4f;

        [Header("Towers")]
        public float constructionRadius = 5f;
        public float upgradeBuildTime = 5f;
        public float repairPerSecond = 10f;
        public float moveStartupTime = 3f;
        public float ruinFootprintRadius = 1.8f;

        [Header("Tower upgrades")]
        public float fireArrowDamage = 6f;
        public float poisonMaxHealthFraction = 0.02f;
        public float wallDamageReduction = 0.4f;
        public float strongerWallsReduction = 0.2f;
        public float largerWallsRangeBonus = 6f;
        public float tarSlow = 0.4f;
        public float stickyTarSlow = 0.65f;
        public float tarDuration = 6f;
        public float largeNozzleRateMultiplier = 1.5f;
        public float largeNozzleRangeBonus = 3f;
        public int scorcherMaxTargets = 5;
        public int biggerSprayMaxTargets = 10;
        public float biggerSprayRangeBonus = 2.5f;
        public float stickyFireDamagePerSecond = 4f;
        public float stickyFireDuration = 3f;
        public float warMineDamageBonus = 0.2f;
        public float sharperWeaponsBonus = 0.35f;
        public float soothingHealPerSecond = 5f;
        public float soothingTeleportRechargeMultiplier = 2f;
        public float cleansingArmorMultiplier = 0.4f;
        public float finisherIntervalMultiplier = 2f;
        public float piercerDamageMultiplier = 0.65f;
        public int piercerExtraTargets = 2;

        [Header("Trooper")]
        public float trooperHealth = 150f;
        public float respawnTime = 15f;
        public float teleportCooldown = 3f;
        public float teleportRange = 10f;
        public int baseWeaponSlots = 1;

        [Header("Events")]
        [Range(0f, 1f)] public float eventChancePerWave = 0.4f;
        public int firstEventWave = 2;
        public float goldChestLifetime = 30f;
        public int goldChestBaseReward = 150;
        public int goldChestRewardPerWave = 25;
        public float tombstoneHealth = 200f;
        public float tombstoneSpawnInterval = 10f;
        public int tombstoneSpawnCount = 2;
        public int ratCount = 6;
        public float ratHealth = 12f;
        public float ratDrainPerSecond = 3f;
        public float idolHealth = 150f;
    }
}
