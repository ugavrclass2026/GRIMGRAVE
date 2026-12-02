using System.Collections.Generic;
using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Towers;
using Grimgrave.Visuals;
using Grimgrave.World;
using UnityEngine;

namespace Grimgrave.FieldEvents
{
    /// <summary>A chest of gold the trooper must reach before it vanishes.</summary>
    public sealed class GoldChestEvent : FieldEvent
    {
        private const float CollectRadius = 1.8f;
        private float remaining;
        private int reward;
        private GameObject model;

        public override FieldEventKind Kind => FieldEventKind.GoldChest;
        public override string Title => "Gold Chest";
        public override string Objective => $"Collect: {reward} gold";
        public override float? TimeRemaining => remaining;

        public void Begin(int waveNumber)
        {
            remaining = Game.Balance.goldChestLifetime;
            reward = Game.Balance.goldChestBaseReward + Game.Balance.goldChestRewardPerWave * waveNumber;
            model = AddModel(ModelLibrary.GoldChest());
            if (ShowVisuals) Effects.CreateAttached(EffectKind.GoldSparkleLoop, transform, Vector3.up * 0.8f).Play();
            SoundPlayer.PlayField(SoundId.ChestAppear, Position, 0.9f);
        }

        private void Update()
        {
            if (!IsActive || !Game.IsRunning) return;
            remaining -= Time.deltaTime;
            if (model != null) model.transform.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 2f) * 6f, 0);

            var trooper = Game.Trooper;
            if (trooper != null && !trooper.IsDead && FieldLayout.FlatDistance(trooper.Position, Position) <= CollectRadius)
            {
                Game.Economy.Add(reward);
                SoundPlayer.PlayField(SoundId.ChestOpen, Position, 1f);
                Effects.Burst(EffectKind.GoldSparkle, Position + Vector3.up, 2.5f);
                End();
            }
            else if (remaining <= 0f)
            {
                Effects.Burst(EffectKind.DeathSmoke, Position + Vector3.up * 0.5f, 1f);
                End();
            }
        }

        protected override void OnEnded()
        {
            if (model != null) model.SetActive(false);
        }
    }

    /// <summary>A cursed grave that keeps raising shamblers until the trooper smashes it. Towers ignore it.</summary>
    public sealed class TombstoneEvent : FieldEvent
    {
        private EventTarget target;
        private float spawnTimer;
        private float healthScale;

        public override FieldEventKind Kind => FieldEventKind.Tombstone;
        public override string Title => "Cursed Tombstone";
        public override string Objective => "Destroy it: it raises shamblers";

        public void Begin(float waveHealthScale)
        {
            healthScale = waveHealthScale;
            spawnTimer = Game.Balance.tombstoneSpawnInterval * 0.5f;
            AddModel(ModelLibrary.CursedTombstone());
            if (ShowVisuals) Effects.CreateAttached(EffectKind.CursedWisps, transform, Vector3.up * 1.2f).Play();
            target = gameObject.AddComponent<EventTarget>();
            target.Initialize(Game.Balance.tombstoneHealth, 0.9f, Vector3.up * 1f);
            target.Destroyed += _ =>
            {
                SoundPlayer.PlayField(SoundId.StoneBreak, Position, 1f);
                Effects.Burst(EffectKind.Dust, Position, 2f);
                Effects.Burst(EffectKind.CursedBurst, Position + Vector3.up, 2f);
                End();
            };
            SoundPlayer.PlayField(SoundId.TombstoneRise, Position, 1f);
        }

        private void Update()
        {
            if (!IsActive || !Game.IsRunning) return;
            spawnTimer -= Time.deltaTime;
            if (spawnTimer > 0f) return;
            spawnTimer = Game.Balance.tombstoneSpawnInterval;

            var shambler = Game.Database.Get(EnemyType.Shambler);
            for (int i = 0; i < Game.Balance.tombstoneSpawnCount; i++)
            {
                Vector3 offset = Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * 1.8f;
                Game.Enemies.Spawn(shambler, Position + offset, healthScale);
                Effects.Burst(EffectKind.Dust, Position + offset, 0.8f);
            }
            SoundPlayer.PlayField(SoundId.TombstoneRise, Position, 0.7f);
        }

        protected override void OnEnded()
        {
            foreach (Transform child in transform) child.gameObject.SetActive(false);
        }
    }

    /// <summary>Rats swarm a tower and gnaw it down until the trooper swats them all.</summary>
    public sealed class RatAttackEvent : FieldEvent
    {
        private readonly List<EventTarget> rats = new List<EventTarget>();
        private readonly List<float> ratAngles = new List<float>();
        private TowerSite tower;
        private float squeakTimer;

        public override FieldEventKind Kind => FieldEventKind.RatAttack;
        public override string Title => "Rat Attack";
        public override string Objective => tower != null && tower.IsBuilt ? $"Clear the rats off the {tower.Definition.displayName}" : "Clear the rats";
        public TowerSite Tower => tower;

        public void Begin(TowerSite site)
        {
            tower = site;
            transform.position = site.Position;
            int count = Game.Balance.ratCount;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Rat") { layer = Layers.Field };
                go.transform.SetParent(transform, false);
                AddModel(ModelLibrary.Rat(), go.transform);
                var rat = go.AddComponent<EventTarget>();
                rat.Initialize(Game.Balance.ratHealth, 0.3f, Vector3.up * 0.1f);
                rat.Destroyed += HandleRatKilled;
                rats.Add(rat);
                ratAngles.Add(i * 360f / count);
            }
            tower.Destroyed += HandleTowerDestroyed;
            SoundPlayer.PlayField(SoundId.RatSqueak, Position, 1f);
        }

        private void HandleRatKilled(EventTarget rat)
        {
            SoundPlayer.PlayField(SoundId.RatSqueak, rat.HitCenter, 0.7f, 1.4f);
            Effects.Burst(EffectKind.Blood, rat.HitCenter, 0.4f);
            rat.gameObject.SetActive(false);
            if (rats.TrueForAll(r => !r.IsAlive)) End();
        }

        private void HandleTowerDestroyed(TowerSite site) => End();

        private void Update()
        {
            if (!IsActive || !Game.IsRunning || tower == null) return;
            transform.position = tower.Position;

            int living = 0;
            float radius = tower.FootprintRadius + 0.2f;
            for (int i = 0; i < rats.Count; i++)
            {
                if (!rats[i].IsAlive) continue;
                living++;
                ratAngles[i] += Time.deltaTime * (35f + i * 9f) * (i % 2 == 0 ? 1f : -1f);
                float angle = ratAngles[i] * Mathf.Deg2Rad;
                Vector3 local = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (radius + Mathf.Sin(Time.time * 3f + i) * 0.3f);
                rats[i].transform.localPosition = local;
                rats[i].transform.localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle)) * (i % 2 == 0 ? 1f : -1f));
            }

            if (!tower.IsHeld && tower.IsBuilt && living > 0)
                tower.TakeDamage(new DamageInfo(Game.Balance.ratDrainPerSecond * living * Time.deltaTime, DamageType.True, DamageSource.Event, tower.Position));

            squeakTimer -= Time.deltaTime;
            if (squeakTimer <= 0f && living > 0)
            {
                squeakTimer = Random.Range(1.5f, 3.5f);
                SoundPlayer.PlayField(SoundId.RatSqueak, Position, 0.5f, Random.Range(0.9f, 1.3f));
            }
        }

        protected override void OnEnded()
        {
            if (tower != null) tower.Destroyed -= HandleTowerDestroyed;
            foreach (var rat in rats)
                if (rat != null) rat.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// A glowing idol that smothers the trooper in darkness and blinds the commander's map to enemies until destroyed.
    /// </summary>
    public sealed class MoonstoneIdolEvent : FieldEvent
    {
        private Transform crystal;

        public override FieldEventKind Kind => FieldEventKind.MoonstoneIdol;
        public override string Title => "Moonstone Idol";
        public override string Objective => "Destroy it: it hides enemies and blinds the trooper";

        public void Begin()
        {
            var model = AddModel(ModelLibrary.MoonstoneIdol());
            crystal = model != null ? model.transform : null;
            if (ShowVisuals)
            {
                Effects.CreateAttached(EffectKind.MoonMotes, transform, Vector3.up * 2f).Play();
                var light = new GameObject("Glow").AddComponent<Light>();
                light.transform.SetParent(transform, false);
                light.transform.localPosition = Vector3.up * 2f;
                light.type = LightType.Point;
                light.color = Palette.Moonstone;
                light.range = 9f;
                light.intensity = 3f;
            }
            var target = gameObject.AddComponent<EventTarget>();
            target.Initialize(Game.Balance.idolHealth, 0.9f, Vector3.up * 1.6f);
            target.Destroyed += _ =>
            {
                SoundPlayer.PlayField(SoundId.GlassShatter, Position + Vector3.up * 2f, 1f, 0.7f);
                Effects.Burst(EffectKind.MoonShatter, Position + Vector3.up * 2f, 2f);
                End();
            };
            SoundPlayer.PlayField(SoundId.IdolHum, Position, 1f);
        }

        private void Update()
        {
            if (crystal != null) crystal.localRotation = Quaternion.Euler(0, Time.time * 20f, 0);
        }

        protected override void OnEnded()
        {
            foreach (Transform child in transform) child.gameObject.SetActive(false);
        }
    }
}
