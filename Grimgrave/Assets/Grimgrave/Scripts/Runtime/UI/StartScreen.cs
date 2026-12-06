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
        private UIButton startButton;
        private float refreshTimer;

        /// <param name="describe">The status lines (rich text), refreshed a few times a second.</param>
        /// <param name="canStart">Whether Start is allowed yet.</param>
        /// <param name="start">Starts the match (locally, or by asking the host).</param>
        /// <param name="openSettings">Opens the settings, or null for no Settings button.</param>
        /// <param name="sideways">Metres to the player's right (negative: left) so it doesn't cover the view.</param>
        public static StartScreen Create(XRRig rig, Func<string> describe, Func<bool> canStart, Action start,
            Action openSettings, float sideways = 0f)
        {
            var go = new GameObject("Start Screen") { layer = Layers.UI };
            var screen = go.AddComponent<StartScreen>();
            screen.describe = describe;
            screen.canStart = canStart;
            screen.start = start;

            UIFactory.Panel(go.transform, "Panel", new Vector2(Width, Height));
            UIFactory.Text(go.transform, "BEFORE THE FIRST WAVE", 0.034f, Palette.UIAccent, new Vector3(0, Height * 0.5f - 0.04f, 0), Width - 0.04f);
            screen.body = UIFactory.Text(go.transform, "", 0.021f, Palette.UIText, new Vector3(0, 0.025f, 0), Width - 0.06f,
                TextAlignmentOptions.TopLeft);
            screen.body.rectTransform.sizeDelta = new Vector2(Width - 0.06f, 0.2f);

            float buttonY = -Height * 0.5f + 0.055f;
            if (openSettings != null)
            {
                screen.startButton = UIFactory.Button(go.transform, "Start the game", new Vector2(0.3f, 0.065f), new Vector3(-0.1f, buttonY, 0), screen.Press);
                UIFactory.Button(go.transform, "Settings", new Vector2(0.17f, 0.065f), new Vector3(0.165f, buttonY, 0), openSettings);
            }
            else
            {
                screen.startButton = UIFactory.Button(go.transform, "Start the game", new Vector2(0.34f, 0.065f), new Vector3(0, buttonY, 0), screen.Press);
            }

            MenuPlacement.InFrontOf(go.transform, rig, 0.7f, 0.1f);
            if (sideways != 0f)
            {
                Vector3 right = Vector3.Cross(Vector3.up, rig.FlatForward).normalized;
                go.transform.position += right * sideways;
                Vector3 facing = go.transform.position - rig.Head.position;
                facing.y = 0f;
                go.transform.rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
            }
            screen.Refresh();
            return screen;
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
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer <= 0f) Refresh();
        }

        private void Refresh()
        {
            refreshTimer = RefreshInterval;
            body.text = describe();
            bool ready = canStart();
            if (startButton.Interactable != ready) startButton.SetInteractable(ready);
        }

        /// <summary>A status line marked ready (green) or still waiting (gold). Plain text: the font has no tick mark.</summary>
        public static string Line(bool done, string text) =>
            (done ? "<color=#7CD67C>READY</color>    " : "<color=#F2C060>WAITING</color>    ") + text;
    }
}
