using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.FieldEvents
{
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
