using System.Collections.Generic;
using System.IO;
using Grimgrave.Core;
using Grimgrave.Enemies;
using Grimgrave.FieldEvents;
using Grimgrave.Towers;
using Grimgrave.Trooper;
using UnityEngine;

namespace Grimgrave.Net
{
    /// <summary>
    /// Everything the Commander's war map needs, packed into one message: the match clock and score, gold,
    /// the chapel, the wave clock, the trooper, all ten tower sites, every enemy and every active event.
    /// Wave plans and walls are not sent: wave plans come from the shared seed, and walls are rebuilt
    /// from the tower sites on each machine.
    /// </summary>
    public static class Snapshot
    {
        // ---- Host: write --------------------------------------------------------------------------

        public static byte[] Capture()
        {
            using var stream = new MemoryStream(2048);
            using var w = new BinaryWriter(stream);
            w.Write(NetSession.MsgSnapshot);

            var manager = Game.Manager;
            w.Write(manager.ElapsedTime);
            w.Write(manager.Kills);
            w.Write(manager.KillScore);
            w.Write(manager.Phase == GamePhase.GameOver);
            w.Write(manager.HasStarted);
            w.Write(manager.TrooperReady);
            w.Write(Game.Economy.ExactGold);
            w.Write(Game.Towers.Core.Health.Current);

            var waves = Game.Waves;
            w.Write((short)waves.WaveNumber);
            w.Write((short)(waves.CurrentPlan != null ? waves.CurrentPlan.Number : 0));
            w.Write(waves.IsSpawning);
            w.Write(waves.TimeUntilNextWave);

            var trooper = Game.Trooper;
            w.Write(trooper.IsDead);
            w.Write(trooper.RespawnRemaining);
            w.Write(trooper.Health.Current);
            w.Write((byte)trooper.Arsenal.Active);
            WriteVector(w, trooper.Body.FeetPosition);
            WriteVector(w, trooper.Body.HeadPosition);

            var sites = Game.Towers.Sites;
            w.Write((byte)sites.Count);
            foreach (var site in sites)
            {
                var s = site.CaptureNetState();
                w.Write((byte)s.State);
                w.Write((byte)s.Type);
                w.Write((byte)s.Upgrade);
                w.Write((byte)s.PendingUpgrade);
                w.Write(s.Progress);
                w.Write(s.Health);
                w.Write(s.MaxHealth);
                w.Write(s.Position.x);
                w.Write(s.Position.z);
                w.Write(s.Held);
                w.Write(s.StartupRemaining);
            }

            var enemies = Game.Enemies.Alive;
            w.Write((ushort)enemies.Count);
            foreach (var enemy in enemies)
            {
                Vector3 p = enemy.transform.position;
                w.Write(enemy.NetId);
                w.Write((byte)enemy.Definition.type);
                w.Write(ToShort(p.x));
                w.Write(ToShort(p.y));
                w.Write(ToShort(p.z));
                w.Write((byte)Mathf.RoundToInt(Mathf.Repeat(enemy.transform.eulerAngles.y, 360f) / 360f * 255f));
                w.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(enemy.Health.Fraction) * 255f));
            }

            var events = Game.Events.Active;
            w.Write((byte)events.Count);
            foreach (var fieldEvent in events)
            {
                w.Write(fieldEvent.NetId);
                w.Write((byte)fieldEvent.Kind);
                w.Write(fieldEvent.Position.x);
                w.Write(fieldEvent.Position.z);
                w.Write(fieldEvent.Title ?? "");
                w.Write(fieldEvent.Objective ?? "");
                w.Write(fieldEvent.TimeRemaining ?? -1f);
            }

            return stream.ToArray();
        }

        // ---- Commander: read ----------------------------------------------------------------------

        private static readonly Dictionary<int, Enemy> replicas = new Dictionary<int, Enemy>();
        private static readonly HashSet<int> seen = new HashSet<int>();
        private static readonly List<int> gone = new List<int>();
        private static readonly List<ReplicaFieldEvent.State> eventStates = new List<ReplicaFieldEvent.State>();

        public static void Reset() => replicas.Clear();

        public static void Apply(BinaryReader r, RemoteTrooperBody trooperBody)
        {
            if (Game.Manager == null) return;

            float elapsed = r.ReadSingle();
            int kills = r.ReadInt32();
            int killScore = r.ReadInt32();
            bool gameOver = r.ReadBoolean();
            bool started = r.ReadBoolean();
            Game.Manager.SetTrooperReady(r.ReadBoolean());
            Game.Economy.SetFromNetwork(r.ReadSingle());
            Game.Towers.Core.Health.SetFromNetwork(Game.Balance.coreHealth, r.ReadSingle());

            int waveNumber = r.ReadInt16();
            int planNumber = r.ReadInt16();
            bool spawning = r.ReadBoolean();
            float untilNext = r.ReadSingle();
            if (planNumber > 0) Game.Waves.ApplyNetworkState(waveNumber, planNumber, spawning, untilNext);

            bool dead = r.ReadBoolean();
            float respawn = r.ReadSingle();
            float health = r.ReadSingle();
            var weapon = (WeaponType)r.ReadByte();
            Vector3 feet = ReadVector(r);
            Vector3 head = ReadVector(r);
            Game.Trooper.ApplyNetworkState(dead, respawn, health, weapon);
            trooperBody.SetPose(feet, head);

            int siteCount = r.ReadByte();
            var sites = Game.Towers.Sites;
            for (int i = 0; i < siteCount; i++)
            {
                var s = new TowerSite.NetState
                {
                    State = (SiteState)r.ReadByte(),
                    Type = (TowerType)r.ReadByte(),
                    Upgrade = (UpgradePath)r.ReadByte(),
                    PendingUpgrade = (UpgradePath)r.ReadByte(),
                    Progress = r.ReadSingle(),
                    Health = r.ReadSingle(),
                    MaxHealth = r.ReadSingle()
                };
                float x = r.ReadSingle(), z = r.ReadSingle();
                s.Position = new Vector3(x, 0f, z);
                s.Held = r.ReadBoolean();
                s.StartupRemaining = r.ReadSingle();
                if (i < sites.Count) sites[i].ApplyNetworkState(s);
            }

            int enemyCount = r.ReadUInt16();
            seen.Clear();
            for (int i = 0; i < enemyCount; i++)
            {
                int id = r.ReadInt32();
                var type = (EnemyType)r.ReadByte();
                var position = new Vector3(FromShort(r.ReadInt16()), FromShort(r.ReadInt16()), FromShort(r.ReadInt16()));
                float yaw = r.ReadByte() / 255f * 360f;
                float fraction = r.ReadByte() / 255f;
                seen.Add(id);
                if (replicas.TryGetValue(id, out var enemy) && enemy != null)
                    enemy.ApplyNetworkState(position, yaw, fraction);
                else
                    replicas[id] = Game.Enemies.SpawnReplica(Game.Database.Get(type), id, position, yaw);
            }
            gone.Clear();
            foreach (var pair in replicas)
                if (!seen.Contains(pair.Key)) gone.Add(pair.Key);
            foreach (int id in gone)
            {
                if (replicas[id] != null) replicas[id].ReplicaDie();
                replicas.Remove(id);
            }

            int eventCount = r.ReadByte();
            eventStates.Clear();
            for (int i = 0; i < eventCount; i++)
            {
                var state = new ReplicaFieldEvent.State
                {
                    NetId = r.ReadInt32(),
                    Kind = (FieldEventKind)r.ReadByte()
                };
                float x = r.ReadSingle(), z = r.ReadSingle();
                state.Position = new Vector3(x, 0f, z);
                state.Title = r.ReadString();
                state.Objective = r.ReadString();
                float time = r.ReadSingle();
                state.TimeRemaining = time >= 0f ? time : (float?)null;
                eventStates.Add(state);
            }
            Game.Events.ApplyNetworkEvents(eventStates);

            // Last, so the game-over screen shows the final numbers.
            Game.Manager.ApplyNetworkState(elapsed, kills, killScore, gameOver, started);
        }

        // ---- Helpers ------------------------------------------------------------------------------

        private static short ToShort(float value) => (short)Mathf.Clamp(Mathf.RoundToInt(value * 100f), short.MinValue, short.MaxValue);
        private static float FromShort(short value) => value / 100f;

        private static void WriteVector(BinaryWriter w, Vector3 v)
        {
            w.Write(v.x);
            w.Write(v.y);
            w.Write(v.z);
        }

        private static Vector3 ReadVector(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    }
}
