using System.Collections.Generic;
using System.Reflection;
using Grimgrave.AI;
using Grimgrave.Commander;
using Grimgrave.Core;
using Grimgrave.Enemies;
using Grimgrave.FieldEvents;
using Grimgrave.Towers;
using Grimgrave.Waves;
using UnityEngine;

namespace Grimgrave.Trailer
{
    /// <summary>Staging helpers: put enemies, towers and events exactly where a shot needs them.</summary>
    public static class Stage
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>Stops everything the shot didn't ask for: waves, random events, the AI commander, and losing.</summary>
        public static void Calm()
        {
            Game.Waves.enabled = false;
            var aiCommander = Game.Manager.GetComponent<AICommander>();
            if (aiCommander != null) Object.Destroy(aiCommander);
            Game.Economy.Add(5000);
            KeepAlive();
        }

        /// <summary>Tops up the chapel and trooper every frame, so their health readouts stay believable.</summary>
        public static void KeepAlive()
        {
            if (Game.Manager == null || Game.Manager.Phase != GamePhase.Running) return;
            var core = Game.Towers.Core.Health;
            if (!core.IsDepleted) core.Heal(core.Max);
            var trooper = Game.Trooper.Health;
            if (!trooper.IsDepleted) trooper.Heal(trooper.Max);
        }

        /// <summary>Fills the game-over tally with the numbers of a long, hard night.</summary>
        public static void LongNight(int waveNumber, int kills, int killScore, float seconds)
        {
            var manager = Game.Manager;
            typeof(GameManager).GetProperty(nameof(GameManager.Kills))?.SetValue(manager, kills);
            typeof(GameManager).GetField("killScore", Private)?.SetValue(manager, killScore);
            typeof(GameManager).GetProperty(nameof(GameManager.ElapsedTime))?.SetValue(manager, seconds);
            typeof(WaveDirector).GetProperty(nameof(WaveDirector.WaveNumber))?.SetValue(Game.Waves, waveNumber);
        }

        public static Enemy Spawn(EnemyType type, Vector3 position, float health = 0f)
        {
            var enemy = Game.Enemies.Spawn(Game.Database.Get(type), position, 1f);
            if (health > 0f) enemy.Health.Reset(health);
            return enemy;
        }

        /// <summary>A loose mob of enemies around <paramref name="center"/>.</summary>
        public static List<Enemy> Horde(EnemyType type, Vector3 center, int count, float spread, float health = 0f, int seed = 1)
        {
            var random = new System.Random(seed);
            var enemies = new List<Enemy>();
            for (int i = 0; i < count; i++)
            {
                var offset = new Vector3((float)random.NextDouble() * 2f - 1f, 0f, (float)random.NextDouble() * 2f - 1f) * spread;
                enemies.Add(Spawn(type, center + offset, health));
            }
            return enemies;
        }

        public static Vector3 Centroid(List<Enemy> enemies)
        {
            Vector3 sum = Vector3.zero;
            int alive = 0;
            foreach (var enemy in enemies)
            {
                if (enemy == null) continue;
                sum += enemy.transform.position;
                alive++;
            }
            return alive > 0 ? sum / alive : Vector3.zero;
        }

        /// <summary>Raises a tower at once, optionally upgraded, and tough enough to survive the shot.</summary>
        public static TowerSite Build(int index, TowerType type, UpgradePath upgrade = UpgradePath.None)
        {
            var site = Game.Towers.Sites[index];
            if (site.State != SiteState.Ruin) return site;
            site.TryOrder(Game.Database.Get(type));
            site.AddWork(1000f);
            if (upgrade != UpgradePath.None)
            {
                site.TryOrderUpgrade(upgrade);
                site.AddWork(1000f);
            }
            site.Health.Reset(1e6f);
            return site;
        }

        /// <summary>Picks a tower up and sets it down elsewhere, skipping the start-up delay unless asked.</summary>
        public static void Relocate(TowerSite site, Vector3 position, bool instant = true)
        {
            site.BeginMove();
            site.EndMove(position);
            if (instant) SkipStartup(site);
        }

        public static void SkipStartup(TowerSite site)
        {
            typeof(TowerSite).GetField("<StartupRemaining>k__BackingField", Private)?.SetValue(site, 0.01f);
        }

        public static void ClearEnemies()
        {
            foreach (var enemy in new List<Enemy>(Game.Enemies.Alive)) enemy.Execute(enemy.HitCenter);
        }

        /// <summary>Rings the wave bell and sends the planned wave right now.</summary>
        public static void StartWave()
        {
            Game.Waves.enabled = true;
            typeof(WaveDirector).GetMethod("BeginWave", Private)?.Invoke(Game.Waves, null);
        }

        public static FieldEvent StartEvent(FieldEventKind kind, Vector3 position)
        {
            var fieldEvent = Game.Events.StartEvent(kind, Game.Waves.CurrentPlan);
            if (kind != FieldEventKind.RatAttack) fieldEvent.transform.position = position;
            return fieldEvent;
        }

        /// <summary>Where a field position appears on the commander's tabletop map.</summary>
        public static Vector3 OnMap(Vector3 field) => Object.FindAnyObjectByType<MapView>().FieldToWorld(field);

        public static MapView Map => Object.FindAnyObjectByType<MapView>();
    }
}
