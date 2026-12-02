using System.Collections.Generic;
using System.Linq;
using Grimgrave.Core;
using Grimgrave.World;
using UnityEngine;

namespace Grimgrave.Waves
{
    /// <summary>A pack of one enemy type leaving the forest at one spawn point.</summary>
    public sealed class SpawnGroup
    {
        public EnemyDefinition Enemy;
        public int Count;
        public int SpawnPointIndex;
        public int Spawned;

        public bool IsComplete => Spawned >= Count;
    }

    /// <summary>Everything one wave will send, known in advance so the commander can warn the trooper.</summary>
    public sealed class WavePlan
    {
        public int Number;
        public float HealthScale;
        public readonly List<Vector3> SpawnPoints = new List<Vector3>();
        public readonly List<SpawnGroup> Groups = new List<SpawnGroup>();

        public bool IsComplete => Groups.All(g => g.IsComplete);

        /// <summary>Enemy counts arriving at one spawn point, for the commander's indicator.</summary>
        public IEnumerable<(EnemyDefinition enemy, int count)> CompositionAt(int spawnPoint) =>
            Groups.Where(g => g.SpawnPointIndex == spawnPoint)
                .GroupBy(g => g.Enemy)
                .Select(g => (g.Key, g.Sum(x => x.Count)));
    }

    /// <summary>
    /// Turns a wave number into a plan: a growing budget is spent on groups of enemies whose difficulty has
    /// unlocked, spread over more spawn points as the night drags on.
    /// </summary>
    public static class WaveGenerator
    {
        /// <summary>The first wave in which an enemy of this difficulty may appear.</summary>
        public static int UnlockWave(int difficulty) => Mathf.CeilToInt(1f + (difficulty - 1) * 1.3f);

        public static WavePlan Generate(int waveNumber, GameDatabase database, System.Random random)
        {
            var balance = database.balance;
            int index = waveNumber - 1;
            var plan = new WavePlan
            {
                Number = waveNumber,
                HealthScale = 1f + balance.healthScalePerWave * index
            };

            int pointCount = Mathf.Clamp(1 + index / Mathf.Max(1, balance.wavesPerExtraSpawnPoint), 1, balance.maxSpawnPoints);
            var sides = new List<int> { 0, 1, 2, 3 };
            for (int i = 0; i < pointCount; i++)
            {
                int side = sides[random.Next(sides.Count)];
                if (sides.Count > 1) sides.Remove(side);
                plan.SpawnPoints.Add(FieldLayout.EdgePoint(side, (float)(random.NextDouble() * 1.6 - 0.8)));
            }

            var unlocked = database.enemies.Where(e => UnlockWave(e.difficulty) <= waveNumber).ToList();
            float budget = balance.baseWaveBudget + balance.waveBudgetLinear * index + balance.waveBudgetQuadratic * index * index;
            float sizeScale = 1f + balance.groupSizeScalePerWave * index;

            // Wave one is always a single, gentle pack of the weakest enemy.
            if (waveNumber == 1)
            {
                var weakest = unlocked.OrderBy(e => e.difficulty).First();
                plan.Groups.Add(new SpawnGroup { Enemy = weakest, Count = weakest.groupSize, SpawnPointIndex = 0 });
                return plan;
            }

            int groupIndex = 0;
            int guard = 0;
            while (guard++ < 64)
            {
                var affordable = unlocked.Where(e => GroupCost(e, balance) <= budget).ToList();
                if (affordable.Count == 0) break;

                // Later waves lean toward tougher enemies.
                float total = affordable.Sum(e => Weight(e, waveNumber));
                float roll = (float)random.NextDouble() * total;
                EnemyDefinition pick = affordable[0];
                foreach (var enemy in affordable)
                {
                    roll -= Weight(enemy, waveNumber);
                    if (roll <= 0f)
                    {
                        pick = enemy;
                        break;
                    }
                }

                budget -= GroupCost(pick, balance);
                plan.Groups.Add(new SpawnGroup
                {
                    Enemy = pick,
                    Count = Mathf.Max(1, Mathf.RoundToInt(pick.groupSize * sizeScale)),
                    SpawnPointIndex = groupIndex++ % pointCount
                });
            }

            if (plan.Groups.Count == 0)
                plan.Groups.Add(new SpawnGroup { Enemy = unlocked[0], Count = unlocked[0].groupSize, SpawnPointIndex = 0 });
            return plan;
        }

        private static float GroupCost(EnemyDefinition enemy, BalanceSettings balance) =>
            enemy.difficulty * balance.groupCostPerDifficulty;

        private static float Weight(EnemyDefinition enemy, int waveNumber)
        {
            int wavesSinceUnlock = waveNumber - UnlockWave(enemy.difficulty);
            return 1f + Mathf.Min(wavesSinceUnlock, 6) * 0.25f * enemy.difficulty / 3f;
        }
    }
}
