using System;
using Grimgrave.Audio;
using Grimgrave.Core;
using UnityEngine;

namespace Grimgrave.Waves
{
    /// <summary>
    /// Runs the wave clock: 30 seconds of preparation, then each wave spawns, and 20 seconds after it has
    /// finished spawning the next begins — forever, until the central tower falls.
    /// </summary>
    public sealed class WaveDirector : MonoBehaviour
    {
        private const float GroupSpread = 2.5f;

        // Each wave's plan comes from the match seed and the wave number, so an online Commander generates
        // exactly the same plans as the host without them being sent over the network.
        private int seed;
        private float countdown;
        private float spawnTimer;

        /// <summary>The number of waves that have started so far.</summary>
        public int WaveNumber { get; private set; }
        public bool IsSpawning { get; private set; }
        /// <summary>Seconds until the next wave, or zero while one is spawning.</summary>
        public float TimeUntilNextWave => IsSpawning ? 0f : Mathf.Max(0f, countdown);
        /// <summary>The wave being spawned, or the next one while counting down.</summary>
        public WavePlan CurrentPlan { get; private set; }

        /// <summary>Raised when the next wave is planned and its warning should go up.</summary>
        public event Action<WavePlan> WaveAnnounced;
        public event Action<WavePlan> WaveStarted;
        public event Action<WavePlan> WaveFinishedSpawning;

        private void Start()
        {
            seed = Net.NetSession.InMatch ? Net.NetSession.MatchSeed : UnityEngine.Random.Range(1, int.MaxValue);
            Announce(1, Game.Balance.firstWaveDelay);
        }

        /// <summary>Starts the first wave's preparation time over (after the physical board was set up).</summary>
        public void RestartPreparation()
        {
            if (WaveNumber <= 1 && !IsSpawning) countdown = Game.Balance.firstWaveDelay;
        }

        private void Announce(int number, float delay)
        {
            CurrentPlan = WaveGenerator.Generate(number, Game.Database, new System.Random(unchecked(seed * 31 + number)));
            countdown = delay;
            IsSpawning = false;
            WaveAnnounced?.Invoke(CurrentPlan);
        }

        /// <summary>Online Commander only: follows the host's wave clock and raises the same events.</summary>
        public void ApplyNetworkState(int waveNumber, int planNumber, bool spawning, float timeUntilNext)
        {
            if (CurrentPlan == null || CurrentPlan.Number != planNumber)
            {
                if (IsSpawning && CurrentPlan != null) WaveFinishedSpawning?.Invoke(CurrentPlan);
                Announce(planNumber, timeUntilNext);
            }
            countdown = timeUntilNext;
            WaveNumber = waveNumber;
            if (spawning && !IsSpawning)
            {
                IsSpawning = true;
                SoundPlayer.PlayGlobal(SoundId.Bell, 0.8f);
                WaveStarted?.Invoke(CurrentPlan);
            }
            else if (!spawning && IsSpawning)
            {
                IsSpawning = false;
                WaveFinishedSpawning?.Invoke(CurrentPlan);
            }
        }

        private void Update()
        {
            if (!Game.IsRunning || Game.Manager.WaitingForBoard) return;
            float dt = Time.deltaTime;

            if (Net.NetSession.IsReplica)
            {
                // Between snapshots, keep the countdown ticking so the map's timers stay smooth.
                if (!IsSpawning) countdown -= dt;
                return;
            }

            if (!IsSpawning)
            {
                countdown -= dt;
                if (countdown <= 0f) BeginWave();
                return;
            }

            spawnTimer -= dt;
            if (spawnTimer > 0f) return;
            spawnTimer = Game.Balance.spawnInterval;

            // Hold back while the field is saturated; the wave only counts as spawned once everyone is out.
            if (Game.Enemies.AliveCount >= Game.Balance.maxAliveEnemies) return;

            foreach (var group in CurrentPlan.Groups)
            {
                if (group.IsComplete) continue;
                Vector3 point = CurrentPlan.SpawnPoints[group.SpawnPointIndex];
                Vector3 tangent = Vector3.Cross(point.normalized, Vector3.up);
                Vector3 offset = tangent * UnityEngine.Random.Range(-GroupSpread, GroupSpread) +
                                 point.normalized * UnityEngine.Random.Range(0f, 3f);
                Game.Enemies.Spawn(group.Enemy, point + offset, CurrentPlan.HealthScale);
                group.Spawned++;
            }

            if (CurrentPlan.IsComplete)
            {
                IsSpawning = false;
                WaveFinishedSpawning?.Invoke(CurrentPlan);
                Announce(WaveNumber + 1, Game.Balance.timeBetweenWaves);
            }
        }

        private void BeginWave()
        {
            WaveNumber = CurrentPlan.Number;
            IsSpawning = true;
            spawnTimer = 0f;
            SoundPlayer.PlayGlobal(SoundId.Bell, 0.8f);
            foreach (var point in CurrentPlan.SpawnPoints)
                SoundPlayer.PlayField(SoundId.Horn, point, 1f);
            WaveStarted?.Invoke(CurrentPlan);
        }
    }
}
