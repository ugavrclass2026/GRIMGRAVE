using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.FieldEvents
{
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
}
