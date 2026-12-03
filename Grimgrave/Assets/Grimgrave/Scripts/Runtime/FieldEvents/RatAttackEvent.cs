using System.Collections.Generic;
using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Towers;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.FieldEvents
{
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
}
