using System;
using System.Collections.Generic;
using Grimgrave.Core;
using Grimgrave.Visuals;
using Grimgrave.XR;
using TMPro;
using UnityEngine;

namespace Grimgrave.UI
{
    /// <summary>
    /// The first thing each player sees in a new match: a few short pages on how their role plays, one page at a
    /// time with Back and Next. Closing it (Got it) is what marks the player ready to start, so the start screen
    /// waits behind it. It can be opened again from the start screen until the match begins.
    /// </summary>
    public sealed class HowToPlay : MonoBehaviour
    {
        public readonly struct Page
        {
            public readonly string Title;
            /// <summary>Re-read while the page is showing, so it can follow settings (e.g. controllers or not).</summary>
            public readonly Func<string> Body;

            public Page(string title, Func<string> body)
            {
                Title = title;
                Body = body;
            }

            public Page(string title, string body) : this(title, () => body) { }
        }

        private const float Width = 0.6f;
        private const float Height = 0.42f;
        private const float RefreshInterval = 0.25f;

        private IReadOnlyList<Page> pages;
        private int index;
        private bool open;
        private GameObject content;
        private TextMeshPro title;
        private TextMeshPro body;
        private TextMeshPro counter;
        private UIButton back;
        private UIButton next;
        private float refreshTimer;
        private XRRig rig;
        private float sideways;

        /// <summary>True from the first time the player closes it.</summary>
        public bool Finished { get; private set; }
        public bool IsOpen => open;
        /// <summary>While this returns true the pages are hidden (e.g. the settings menu is open in front of them).</summary>
        public Func<bool> HideWhen { get; set; }
        public event Action Closed;

        /// <param name="heading">A small line above every page, e.g. "HOW TO PLAY: THE WATCHER".</param>
        /// <param name="sideways">Metres to the player's right (negative: left), matching the start screen.</param>
        public static HowToPlay Create(XRRig rig, string heading, IReadOnlyList<Page> pages, float sideways = 0f)
        {
            var go = new GameObject("How To Play") { layer = Layers.UI };
            var help = go.AddComponent<HowToPlay>();
            help.pages = pages;
            help.rig = rig;
            help.sideways = sideways;
            help.content = VisualFactory.CreateEmpty("Content", go.transform, Layers.UI);
            var root = help.content.transform;

            UIFactory.Panel(root, "Panel", new Vector2(Width, Height));
            const float inner = Width - 0.07f;
            UIFactory.FitInto(UIFactory.Text(root, heading, 0.017f, Palette.UITextDim, new Vector3(0, Height * 0.5f - 0.03f, 0), inner),
                new Vector2(inner, 0.025f));
            help.title = UIFactory.FitInto(UIFactory.Text(root, "", 0.034f, Palette.UIAccent, new Vector3(0, Height * 0.5f - 0.072f, 0), inner),
                new Vector2(inner, 0.045f));
            // The body fills the space between the title and the buttons, shrinking rather than spilling over them.
            help.body = UIFactory.FitInto(UIFactory.Text(root, "", 0.02f, Palette.UIText, new Vector3(0, -0.003f, 0), inner, TextAlignmentOptions.TopLeft),
                new Vector2(inner, 0.205f), 0.014f);
            help.body.lineSpacing = 12f;

            float buttonY = -Height * 0.5f + 0.05f;
            help.back = UIFactory.Button(root, "Back", new Vector2(0.14f, 0.06f), new Vector3(-Width * 0.5f + 0.105f, buttonY, 0), () => help.Turn(-1));
            help.next = UIFactory.Button(root, "Next", new Vector2(0.17f, 0.06f), new Vector3(Width * 0.5f - 0.12f, buttonY, 0), () => help.Turn(1));
            help.counter = UIFactory.Text(root, "", 0.02f, Palette.UITextDim, new Vector3(0, buttonY, 0), 0.12f);

            help.Open();
            return help;
        }

        /// <summary>Shows the pages again from the first.</summary>
        public void Open()
        {
            open = true;
            index = 0;
            Place();
            ShowPage();
        }

        private void Turn(int step)
        {
            if (index + step >= pages.Count)
            {
                open = false;
                Finished = true;
                content.SetActive(false);
                Closed?.Invoke();
                return;
            }
            index = Mathf.Clamp(index + step, 0, pages.Count - 1);
            ShowPage();
        }

        private void ShowPage()
        {
            var page = pages[index];
            title.text = page.Title;
            body.text = page.Body();
            counter.text = $"{index + 1} / {pages.Count}";
            back.gameObject.SetActive(index > 0);
            bool last = index == pages.Count - 1;
            next.SetLabel(last ? "Got it" : "Next");
            refreshTimer = RefreshInterval;
        }

        private void Update()
        {
            if (Game.Manager == null || Game.Manager.HasStarted || !Game.IsRunning)
            {
                Destroy(gameObject);
                return;
            }
            bool visible = open && (HideWhen == null || !HideWhen());
            if (content.activeSelf != visible)
            {
                // Coming back after e.g. lining the table up again: settle over the map where it now is.
                if (visible) Place();
                content.SetActive(visible);
            }
            if (!visible) return;
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = RefreshInterval;
            body.text = pages[index].Body();
        }

        private void Place() => MenuPlacement.Centered(transform, rig, 0.7f, 0.1f, sideways);

        /// <summary>A highlighted word or control name for a page's body.</summary>
        public static string Key(string text) => $"<color=#F2C060>{text}</color>";
    }
}
