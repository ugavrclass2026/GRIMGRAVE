using Grimgrave.Audio;
using Grimgrave.Core;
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
}
