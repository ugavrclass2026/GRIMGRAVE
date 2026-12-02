using System.Text;
using Grimgrave.Core;
using Grimgrave.FieldEvents;
using Grimgrave.Towers;
using Grimgrave.UI;
using Grimgrave.Visuals;
using Grimgrave.World;
using Grimgrave.XR;
using TMPro;
using UnityEngine;

namespace Grimgrave.Trooper
{
    /// <summary>
    /// A small brass plate on the off-hand gauntlet: health, teleport charge, gold, the wave clock and the
    /// most pressing objective.
    /// </summary>
    public sealed class WristHud : MonoBehaviour
    {
        private const float RefreshInterval = 0.2f;

        private TextMeshPro text;
        private readonly StringBuilder builder = new StringBuilder();
        private float refreshTimer;

        public static WristHud Create(HandRig hand)
        {
            var go = VisualFactory.CreateEmpty("Wrist HUD", hand.Grip);
            var hud = go.AddComponent<WristHud>();
            hud.Attach(hand);
            return hud;
        }

        public void Attach(HandRig hand)
        {
            transform.SetParent(hand.Grip, false);
            float side = hand.Hand == Hand.Left ? 1f : -1f;
            transform.localPosition = new Vector3(side * 0.035f, 0.035f, -0.13f);
            transform.localRotation = Quaternion.Euler(60f, side * -25f, 0f);

            if (text != null) return;
            var plate = VisualFactory.CreateMesh("Plate", ModelLibrary.UnitCube(), transform, VisualFactory.Opaque(new Color(0.12f, 0.09f, 0.07f)));
            plate.transform.localScale = new Vector3(0.13f, 0.075f, 0.004f);
            plate.transform.localPosition = new Vector3(0, 0, 0.003f);
            var rim = VisualFactory.CreateMesh("Rim", ModelLibrary.UnitCube(), transform, VisualFactory.Opaque(Palette.UIPanelEdge));
            rim.transform.localScale = new Vector3(0.136f, 0.081f, 0.003f);
            rim.transform.localPosition = new Vector3(0, 0, 0.005f);
            text = UIFactory.Text(transform, "", 0.0085f, Palette.UIText, Vector3.zero, 0.124f, TextAlignmentOptions.Left, 0);
            text.rectTransform.sizeDelta = new Vector2(0.124f, 0.07f);
            text.lineSpacing = -10f;
        }

        private void Update()
        {
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f || Game.Trooper == null) return;
            refreshTimer = RefreshInterval;

            var trooper = Game.Trooper;
            var waves = Game.Waves;
            builder.Clear();
            builder.Append($"<color=#E05048>Health {Mathf.CeilToInt(trooper.Health.Current)}</color>   ");
            builder.Append(trooper.TeleportReady ? "<color=#F0C870>Blink ready</color>" : $"<color=#8A8A90>Blink {Mathf.RoundToInt(trooper.TeleportCharge * 100)}%</color>");
            builder.Append($"\n<color=#F2C060>Gold {Game.Economy.Gold}</color>   ");
            if (waves.IsSpawning) builder.Append($"Wave {waves.WaveNumber} rising");
            else builder.Append($"Wave {waves.CurrentPlan.Number} in {Mathf.CeilToInt(waves.TimeUntilNextWave)}s");
            builder.Append($"\nFoes on field {Game.Enemies.AliveCount}");
            if (trooper.Arsenal.Holstered.HasValue)
                builder.Append($"   Hip: {Game.Database.Get(trooper.Arsenal.Holstered.Value).displayName}");
            builder.Append("\n<color=#9FD0FF>").Append(Objective(trooper)).Append("</color>");
            text.text = builder.ToString();
        }

        /// <summary>The most urgent thing for the trooper to do, in a few words.</summary>
        private static string Objective(TrooperUnit trooper)
        {
            var work = Game.Towers.CurrentWorkSite;
            if (work != null && work.AwaitsTrooper)
                return $"Raising {(work.State == SiteState.Ordered ? work.PendingDefinition.displayName : work.Definition.displayName)} {Mathf.RoundToInt(work.Progress * 100)}%";
            if (work != null && work.NeedsRepair) return $"Repairing {work.Definition.displayName}";

            TowerSite nearestOrder = null;
            float best = float.MaxValue;
            foreach (var site in Game.Towers.Sites)
            {
                if (!site.AwaitsTrooper || site.IsHeld) continue;
                float distance = FieldLayout.FlatDistance(site.Position, trooper.Position);
                if (distance < best)
                {
                    best = distance;
                    nearestOrder = site;
                }
            }
            if (nearestOrder != null) return $"Commander's order: build at the gold beacon ({Mathf.RoundToInt(best)}m)";

            foreach (var fieldEvent in Game.Events.Active)
                return $"{fieldEvent.Title}: {fieldEvent.Objective}";
            return "Hold the line";
        }
    }
}
