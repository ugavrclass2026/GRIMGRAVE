using Grimgrave.Audio;
using Grimgrave.Commander;
using Grimgrave.Enemies;
using Grimgrave.FieldEvents;
using Grimgrave.Towers;
using Grimgrave.Trooper;
using Grimgrave.Waves;

namespace Grimgrave.Core
{
    /// <summary>
    /// Service locator for the running match. Populated by <see cref="GameBootstrap"/>.
    /// </summary>
    public static class Game
    {
        public static GameDatabase Database { get; private set; }
        public static BalanceSettings Balance => Database.balance;
        public static PlayerRole LocalRole => GameSession.LocalRole;

        public static GameManager Manager { get; private set; }
        public static Economy Economy { get; private set; }
        public static EnemyManager Enemies { get; private set; }
        public static TowerManager Towers { get; private set; }
        public static WaveDirector Waves { get; private set; }
        public static EventDirector Events { get; private set; }
        public static TrooperUnit Trooper { get; private set; }
        public static PingSystem Pings { get; private set; }

        public static bool IsRunning => Manager != null && Manager.Phase == GamePhase.Running;

        public static void Initialize(GameDatabase database)
        {
            Database = database;
            SoundLibrary.EnsureGenerated();
        }

        public static void Register(GameManager manager, Economy economy, EnemyManager enemies, TowerManager towers,
            WaveDirector waves, EventDirector events, PingSystem pings)
        {
            Manager = manager;
            Economy = economy;
            Enemies = enemies;
            Towers = towers;
            Waves = waves;
            Events = events;
            Pings = pings;
        }

        public static void RegisterTrooper(TrooperUnit trooper) => Trooper = trooper;

        public static void Clear()
        {
            Manager = null;
            Economy = null;
            Enemies = null;
            Towers = null;
            Waves = null;
            Events = null;
            Trooper = null;
            Pings = null;
        }
    }
}
