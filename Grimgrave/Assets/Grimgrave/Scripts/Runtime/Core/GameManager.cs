using System;
using UnityEngine;

namespace Grimgrave.Core
{
    public enum GamePhase
    {
        Running,
        GameOver
    }

    /// <summary>
    /// Tracks the match lifecycle, pause state and score.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        private const int ScorePerWave = 50;

        public GamePhase Phase { get; private set; } = GamePhase.Running;
        public float ElapsedTime { get; private set; }
        public int Kills { get; private set; }
        public bool IsPaused { get; private set; }
        /// <summary>
        /// Physical pieces: the match has loaded but waits for the Commander to stand all ten pieces on the real
        /// board. Waves, gold and the clock don't run; the Trooper can already walk around.
        /// </summary>
        public bool WaitingForBoard { get; private set; }

        private int killScore;

        public event Action GameOver;
        public event Action<bool> PauseChanged;

        public int WavesSurvived => Mathf.Max(0, Game.Waves.WaveNumber - 1);
        public int Score => killScore + WavesSurvived * ScorePerWave;
        public int KillScore => killScore;

        private void Update()
        {
            if (Phase == GamePhase.Running && !WaitingForBoard && !Net.NetSession.IsReplica)
                ElapsedTime += Time.deltaTime;
        }

        public void RegisterKill(EnemyDefinition enemy)
        {
            if (Phase != GamePhase.Running) return;
            Kills++;
            killScore += enemy.scoreValue;
        }

        public void TriggerGameOver()
        {
            if (Phase == GamePhase.GameOver) return;
            Phase = GamePhase.GameOver;
            SetPaused(false);
            GameOver?.Invoke();
        }

        public void SetWaitingForBoard(bool waiting) => WaitingForBoard = waiting;

        /// <summary>Single-player only: freezes the simulation while a menu is open.</summary>
        public void SetPaused(bool paused)
        {
            // Online, one player's menu must not freeze the other player's game.
            if (paused && Net.NetSession.InMatch) return;
            if (IsPaused == paused) return;
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            PauseChanged?.Invoke(paused);
        }

        /// <summary>Online Commander only: copies the host's match clock, score and outcome.</summary>
        public void ApplyNetworkState(float elapsed, int kills, int score, bool gameOver)
        {
            ElapsedTime = elapsed;
            Kills = kills;
            killScore = score;
            if (gameOver) TriggerGameOver();
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
        }
    }
}
