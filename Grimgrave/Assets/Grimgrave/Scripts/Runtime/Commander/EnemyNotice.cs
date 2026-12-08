using System.Collections.Generic;
using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Enemies;
using Grimgrave.UI;
using Grimgrave.Visuals;
using TMPro;
using UnityEngine;

namespace Grimgrave.Commander
{
    /// <summary>
    /// The first time a kind of enemy shows up in a match, a small note floats over the far edge of the war
    /// table for a few seconds: what it is and what beats it. Several new kinds at once are shown in turn.
    /// It has no buttons and nothing to press, so it never gets in the way of the map or the menus.
    /// </summary>
    public sealed class EnemyNotice : MonoBehaviour
    {
        private const float Width = 0.46f;
        private const float Height = 0.15f;
        private const float ShowTime = 6f;
        private const float GrowTime = 0.18f;

        private WarTable table;
        private Transform head;
        private Transform panel;
        private TextMeshPro title;
        private TextMeshPro body;
        private readonly HashSet<EnemyType> seen = new HashSet<EnemyType>();
        private readonly Queue<EnemyDefinition> queue = new Queue<EnemyDefinition>();
        private float shownAt = -100f;
        private bool showing;

        /// <summary>
        /// While this returns true (a menu is open over the table) the note waits, its time paused, so it never
        /// overlaps a menu or gets lost behind one.
        /// </summary>
        public System.Func<bool> HideWhen { get; set; }

        public static EnemyNotice Create(WarTable table, Transform head)
        {
            var go = new GameObject("Enemy Notice") { layer = Layers.UI };
            var notice = go.AddComponent<EnemyNotice>();
            notice.table = table;
            notice.head = head;
            notice.panel = VisualFactory.CreateEmpty("Panel", go.transform, Layers.UI).transform;
            UIFactory.Panel(notice.panel, "Background", new Vector2(Width, Height));
            notice.title = UIFactory.FitInto(UIFactory.Text(notice.panel, "", 0.024f, Palette.UIAccent, new Vector3(0, Height * 0.5f - 0.028f, 0), Width - 0.04f),
                new Vector2(Width - 0.04f, 0.032f));
            notice.body = UIFactory.FitInto(UIFactory.Text(notice.panel, "", 0.017f, Palette.UIText, new Vector3(0, -0.022f, 0), Width - 0.04f, TextAlignmentOptions.Top),
                new Vector2(Width - 0.04f, 0.085f), 0.011f);
            notice.panel.gameObject.SetActive(false);
            Game.Enemies.Spawned += notice.HandleSpawned;
            return notice;
        }

        private void OnDestroy()
        {
            if (Game.Enemies != null) Game.Enemies.Spawned -= HandleSpawned;
        }

        private void HandleSpawned(Enemy enemy)
        {
            if (enemy == null || enemy.Definition == null || !seen.Add(enemy.Definition.type)) return;
            queue.Enqueue(enemy.Definition);
        }

        private void Update()
        {
            if (!Game.IsRunning)
            {
                queue.Clear();
                Hide();
                return;
            }

            bool blocked = HideWhen != null && HideWhen();
            if (blocked)
            {
                if (showing)
                {
                    shownAt += Time.unscaledDeltaTime;
                    if (panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
                }
                return;
            }
            if (showing && !panel.gameObject.activeSelf) panel.gameObject.SetActive(true);

            float age = Time.unscaledTime - shownAt;
            if (showing && age >= ShowTime) Hide();
            if (!showing && queue.Count > 0) Show(queue.Dequeue());
            if (!showing) return;

            // Grows in and shrinks away rather than popping.
            age = Time.unscaledTime - shownAt;
            float grow = Mathf.Clamp01(Mathf.Min(age, ShowTime - age) / GrowTime);
            panel.localScale = Vector3.one * Mathf.SmoothStep(0f, 1f, grow);
            Place();
        }

        private void Show(EnemyDefinition enemy)
        {
            showing = true;
            shownAt = Time.unscaledTime;
            title.text = $"NEW ENEMY: {enemy.displayName.ToUpperInvariant()}";
            var (about, weakness) = Describe(enemy);
            body.text = $"{about}\n<color=#F2C060>Weak to:</color> {weakness}";
            panel.gameObject.SetActive(true);
            panel.localScale = Vector3.zero;
            Place();
            SoundPlayer.PlayGlobal(SoundId.Bell, 0.35f);
        }

        private void Hide()
        {
            if (!showing) return;
            showing = false;
            panel.gameObject.SetActive(false);
        }

        /// <summary>Above the far edge of the table, turned to the player, high enough to leave the map clear.</summary>
        private void Place()
        {
            Transform t = table.transform;
            Vector3 position = table.Top.position + t.forward * (WarTable.Depth * 0.5f) + Vector3.up * 0.33f;
            Vector3 facing = position - head.position;
            facing.y = 0f;
            transform.position = position;
            if (facing.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
        }

        private static (string about, string weakness) Describe(EnemyDefinition enemy)
        {
            switch (enemy.type)
            {
                case EnemyType.Shambler:
                    return ("Slow and weak, but comes in big groups.", "Scorchers, which burn whole crowds.");
                case EnemyType.GigaShambler:
                    return ("A huge brute that walks around walls, straight for the chapel.",
                        "Executors, or tar then fire: tarred enemies take triple fire damage.");
                case EnemyType.Wraith:
                    return ("Fast and flies over walls, but fragile.", "Archer Outposts, which pick it off from afar.");
                case EnemyType.Hollow:
                    return ("Heavily armoured: arrows and stakes barely scratch it.", "Fire, which ignores armour (Scorchers, Fire Arrows).");
                case EnemyType.Spider:
                    return ("Very fast, and hunts the Keeper. Dies to a single hit.", "The Keeper's weapons and Holy Fountains.");
                case EnemyType.Gargoyle:
                    return ("Flies over walls to attack your towers. Armoured, and can't be tarred.",
                        "Fire, which ignores armour, and Executor stakes.");
                default:
                    return ("A new kind of enemy.", "Watch how it moves and adapt.");
            }
        }
    }
}
