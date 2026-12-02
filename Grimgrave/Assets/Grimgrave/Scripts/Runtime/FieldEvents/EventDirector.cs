using System;
using System.Collections.Generic;
using System.Linq;
using Grimgrave.Core;
using Grimgrave.Waves;
using Grimgrave.World;
using UnityEngine;

namespace Grimgrave.FieldEvents
{
    /// <summary>
    /// Rolls for an event at the start of every wave and tracks the ones in progress.
    /// </summary>
    public sealed class EventDirector : MonoBehaviour
    {
        private readonly List<FieldEvent> active = new List<FieldEvent>();

        public IReadOnlyList<FieldEvent> Active => active;
        /// <summary>True while a moonstone idol stands: the trooper is shrouded and the map hides enemies.</summary>
        public bool IsDarknessActive => active.Any(e => e.Kind == FieldEventKind.MoonstoneIdol);

        public event Action<FieldEvent> EventStarted;
        public event Action<FieldEvent> EventEnded;

        private void Start()
        {
            Game.Waves.WaveStarted += HandleWaveStarted;
        }

        private void HandleWaveStarted(WavePlan plan)
        {
            var balance = Game.Balance;
            if (plan.Number < balance.firstEventWave || UnityEngine.Random.value > balance.eventChancePerWave) return;

            var options = new List<FieldEventKind> { FieldEventKind.GoldChest, FieldEventKind.Tombstone };
            if (!IsDarknessActive) options.Add(FieldEventKind.MoonstoneIdol);
            if (Game.Towers.Sites.Any(CanInfest)) options.Add(FieldEventKind.RatAttack);
            StartEvent(options[UnityEngine.Random.Range(0, options.Count)], plan);
        }

        private bool CanInfest(Towers.TowerSite site) =>
            site.IsBuilt && !site.IsHeld && !active.Any(e => e is RatAttackEvent rats && rats.Tower == site);

        public FieldEvent StartEvent(FieldEventKind kind, WavePlan plan)
        {
            var go = new GameObject(kind.ToString()) { layer = Layers.Field };
            go.transform.SetParent(transform, false);
            go.transform.position = FindFreeSpot();
            go.transform.rotation = Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0);

            FieldEvent fieldEvent;
            switch (kind)
            {
                case FieldEventKind.GoldChest:
                    var chest = go.AddComponent<GoldChestEvent>();
                    chest.Begin(plan.Number);
                    fieldEvent = chest;
                    break;
                case FieldEventKind.Tombstone:
                    var tombstone = go.AddComponent<TombstoneEvent>();
                    tombstone.Begin(plan.HealthScale);
                    fieldEvent = tombstone;
                    break;
                case FieldEventKind.RatAttack:
                    var candidates = Game.Towers.Sites.Where(CanInfest).ToList();
                    var rats = go.AddComponent<RatAttackEvent>();
                    rats.Begin(candidates[UnityEngine.Random.Range(0, candidates.Count)]);
                    fieldEvent = rats;
                    break;
                default:
                    var idol = go.AddComponent<MoonstoneIdolEvent>();
                    idol.Begin();
                    fieldEvent = idol;
                    break;
            }

            active.Add(fieldEvent);
            fieldEvent.Ended += HandleEnded;
            EventStarted?.Invoke(fieldEvent);
            return fieldEvent;
        }

        private void HandleEnded(FieldEvent fieldEvent)
        {
            active.Remove(fieldEvent);
            EventEnded?.Invoke(fieldEvent);
        }

        private static Vector3 FindFreeSpot()
        {
            for (int attempt = 0; attempt < 40; attempt++)
            {
                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float distance = UnityEngine.Random.Range(8f, FieldLayout.HalfSize - 3f);
                Vector3 candidate = FieldLayout.Clamp(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance, 3f);
                if (Game.Towers.Sites.All(s => FieldLayout.FlatDistance(s.Position, candidate) > s.FootprintRadius + 3f))
                    return candidate;
            }
            return new Vector3(12f, 0f, 12f);
        }
    }
}
