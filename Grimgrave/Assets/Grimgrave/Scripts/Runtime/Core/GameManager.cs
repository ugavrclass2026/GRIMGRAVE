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
        /// False while both players get ready (the Trooper finds their feet, the Commander sets up the board).
        /// Waves, gold and the clock wait until either player presses Start.
        /// </summary>
        public bool HasStarted { get; private set; }
        /// <summary>The Commander is ready to begin (with physical pieces: the board is set up). Host's view.</summary>
        public bool CommanderReady { get; private set; }
        /// <summary>The Trooper has read how to play (online, the host's view copied to the Commander).</summary>
        public bool TrooperReady { get; private set; }
        /// <summary>What the Commander is doing before the start, for the Trooper's screen.</summary>
        public string CommanderStatus { get; private set; } = "";

        private int killScore;

        public event Action GameOver;
        public event Action Started;
        public event Action<bool> PauseChanged;

        public int WavesSurvived => Mathf.Max(0, Game.Waves.WaveNumber - 1);
        public int Score => killScore + WavesSurvived * ScorePerWave;
        public int KillScore => killScore;

        private void Update()
        {
            if (Phase == GamePhase.Running && HasStarted && !Net.NetSession.IsReplica)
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

        /// <summary>Begins the match: the first wave's countdown starts now. Runs where the simulation runs.</summary>
        public void StartMatch()
        {
            if (HasStarted || Phase != GamePhase.Running) return;
            HasStarted = true;
            Game.Waves.RestartPreparation();
            Started?.Invoke();
        }

        public void SetCommanderStatus(bool ready, string status)
        {
            CommanderReady = ready;
            CommanderStatus = status ?? "";
        }

        public void SetTrooperReady(bool ready) => TrooperReady = ready;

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
        public void ApplyNetworkState(float elapsed, int kills, int score, bool gameOver, bool started)
        {
            if (started && !HasStarted)
            {
                HasStarted = true;
                Started?.Invoke();
            }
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
