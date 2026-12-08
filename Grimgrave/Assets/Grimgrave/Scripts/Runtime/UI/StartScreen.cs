using System;
using Grimgrave.Core;
using Grimgrave.Visuals;
using Grimgrave.XR;
using TMPro;
using UnityEngine;

namespace Grimgrave.UI
{
    /// <summary>
    /// Shown to each player when the match loads, before the first wave: who is in, what is still being set up,
    /// and a Start button. Either player's Start begins the match for both; until then waves, gold and the
    /// clock wait. Closes itself once the match has started.
    /// </summary>
    public sealed class StartScreen : MonoBehaviour
    {
        private const float Width = 0.56f;
        private const float Height = 0.42f;
        private const float RefreshInterval = 0.25f;

        private Func<string> describe;
        private Func<bool> canStart;
        private Action start;
        private TextMeshPro body;
        private TextMeshPro sideBody;
        private Func<string> describeSide;
        private UIButton startButton;
        private float refreshTimer;
        private GameObject content;

        /// <summary>
        /// While this returns true the screen is hidden, e.g. while the settings menu is open in front of it, so
        /// the two never overlap.
        /// </summary>
        public Func<bool> HideWhen { get; set; }

        /// <param name="describe">The status lines (rich text), refreshed a few times a second.</param>
        /// <param name="canStart">Whether Start is allowed yet.</param>
        /// <param name="start">Starts the match (locally, or by asking the host).</param>
        /// <param name="openSettings">Opens the settings, or null for no Settings button.</param>
        /// <param name="sideways">Metres to the player's right (negative: left) so it doesn't cover the view.</param>
        /// <param name="openHelp">Opens the how-to-play pages again, or null for no button.</param>
        public static StartScreen Create(XRRig rig, Func<string> describe, Func<bool> canStart, Action start,
            Action openSettings, float sideways = 0f, Action openHelp = null)
        {
            var go = new GameObject("Start Screen") { layer = Layers.UI };
            var screen = go.AddComponent<StartScreen>();
            screen.describe = describe;
            screen.canStart = canStart;
            screen.start = start;
            screen.content = VisualFactory.CreateEmpty("Content", go.transform, Layers.UI);
            var root = screen.content.transform;

            UIFactory.Panel(root, "Panel", new Vector2(Width, Height));
            UIFactory.FitInto(UIFactory.Text(root, "BEFORE THE FIRST WAVE", 0.034f, Palette.UIAccent, new Vector3(0, Height * 0.5f - 0.04f, 0), Width - 0.04f),
                new Vector2(Width - 0.06f, 0.045f));
            screen.body = UIFactory.Text(root, "", 0.021f, Palette.UIText, new Vector3(0, 0.025f, 0), Width - 0.06f,
                TextAlignmentOptions.TopLeft);
            UIFactory.FitInto(screen.body, new Vector2(Width - 0.06f, 0.2f), 0.013f); // never runs into the buttons

            float buttonY = -Height * 0.5f + 0.055f;
            // Start, then How to play and Settings when there are any, laid out left to right in one row.
            var row = new System.Collections.Generic.List<(string label, float width, Action click)>();
            row.Add(("Start the game", openSettings == null && openHelp == null ? 0.34f : 0.21f, (Action)screen.Press));
            if (openHelp != null) row.Add(("How to play", 0.16f, openHelp));
            if (openSettings != null) row.Add(("Settings", 0.13f, openSettings));
            const float gap = 0.015f;
            float total = -gap;
            foreach (var item in row) total += item.width + gap;
            float x = -total * 0.5f;
            foreach (var (label, width, click) in row)
            {
                var button = UIFactory.Button(root, label, new Vector2(width, 0.065f), new Vector3(x + width * 0.5f, buttonY, 0), click);
                if (screen.startButton == null) screen.startButton = button;
                x += width + gap;
            }

            MenuPlacement.InFrontOf(go.transform, rig, 0.7f, 0.1f, sideways);
            screen.Refresh();
            return screen;
        }

        /// <summary>
        /// Adds a panel beside the screen, angled in toward the player (e.g. the controls). Its text is refreshed
        /// with the status, so it can follow settings such as the weapon hand.
        /// </summary>
        public void AddSidePanel(string title, Func<string> describe, float width = 0.5f)
        {
            const float gap = 0.03f;
            const float angle = 28f;
            var side = VisualFactory.CreateEmpty(title, content.transform, Layers.UI).transform;
            float half = width * 0.5f;
            side.localPosition = new Vector3(Width * 0.5f + gap + half * Mathf.Cos(angle * Mathf.Deg2Rad), 0f,
                -half * Mathf.Sin(angle * Mathf.Deg2Rad));
            side.localRotation = Quaternion.Euler(0f, angle, 0f);
            UIFactory.Panel(side, "Panel", new Vector2(width, Height));
            UIFactory.Text(side, title, 0.034f, Palette.UIAccent, new Vector3(0, Height * 0.5f - 0.04f, 0), width - 0.04f);
            sideBody = UIFactory.Text(side, "", 0.0185f, Palette.UIText, new Vector3(0, -0.025f, 0), width - 0.05f, TextAlignmentOptions.TopLeft);
            UIFactory.FitInto(sideBody, new Vector2(width - 0.05f, Height - 0.1f));
            describeSide = describe;
            Refresh();
        }

        private void Press()
        {
            if (!canStart()) return;
            start();
            startButton.SetInteractable(false);
        }

        private void Update()
        {
            if (Game.Manager == null || Game.Manager.HasStarted || !Game.IsRunning)
            {
                Destroy(gameObject);
                return;
            }
            bool hidden = HideWhen != null && HideWhen();
            if (content.activeSelf == hidden) content.SetActive(!hidden);
            if (hidden) return;
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f) Refresh();
        }

        private void Refresh()
        {
            refreshTimer = RefreshInterval;
            body.text = describe();
            if (sideBody != null) sideBody.text = describeSide();
            bool ready = canStart();
            if (startButton.Interactable != ready) startButton.SetInteractable(ready);
        }

        /// <summary>A status line marked ready (green) or still waiting (gold). Plain text: the font has no tick mark.</summary>
        public static string Line(bool done, string text) =>
            (done ? "<color=#7CD67C>READY</color>    " : "<color=#F2C060>WAITING</color>    ") + text;
    }
}
