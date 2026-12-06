using System.Collections.Generic;
using Grimgrave.Core;
using Grimgrave.Towers;
using Grimgrave.UI;
using Grimgrave.Visuals;
using TMPro;
using UnityEngine;

namespace Grimgrave.Commander
{
    /// <summary>
    /// The order sheet that floats above a selected piece: choose a tower for a ruin, pick an upgrade, or cancel
    /// an order the trooper has not finished.
    /// </summary>
    public sealed class TowerMenu : MonoBehaviour
    {
        private const float Width = 0.46f;
        private const float RefreshInterval = 0.25f;

        private TowerSite site;
        private Transform head;
        private Transform content;
        private TextMeshPro status;
        private readonly List<(UIButton button, int cost)> costButtons = new List<(UIButton, int)>();
        private float refreshTimer;
        private string builtFor;
        private bool onPlatform;

        public TowerSite Site => site;
        public System.Action Closed;

        public static TowerMenu Create(Transform head)
        {
            var go = new GameObject("Tower Orders") { layer = Layers.UI };
            var menu = go.AddComponent<TowerMenu>();
            menu.head = head;
            go.SetActive(false);
            return menu;
        }

        /// <summary>
        /// Opens the orders for a building. With physical pieces the piece sits on the upgrade platform while
        /// its building is "held", so the menu stays open for it instead of closing as it would for a carry.
        /// </summary>
        public void Show(TowerSite target, Vector3 anchor, bool fromPlatform = false)
        {
            if (site != null) site.Changed -= HandleChanged;
            site = target;
            onPlatform = fromPlatform;
            site.Changed += HandleChanged;
            gameObject.SetActive(true);

            Vector3 toHead = head.position - anchor;
            toHead.y = 0f;
            transform.position = anchor + Vector3.up * 0.22f + toHead.normalized * 0.12f;
            Vector3 facing = transform.position - head.position;
            facing.y = 0f;
            transform.rotation = Quaternion.LookRotation(facing.normalized, Vector3.up) * Quaternion.Euler(12f, 0f, 0f);
            Rebuild();
        }

        public void Hide()
        {
            if (site != null) site.Changed -= HandleChanged;
            site = null;
            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        private void HandleChanged(TowerSite changed)
        {
            if (changed.IsHeld && !onPlatform) Hide();
            else Rebuild();
        }

        private string Signature() => $"{site.State}|{site.Definition?.type}|{site.Upgrade}|{site.PendingUpgrade}";

        private void Rebuild()
        {
            if (content != null) Destroy(content.gameObject);
            costButtons.Clear();
            content = VisualFactory.CreateEmpty("Content", transform, Layers.UI).transform;
            builtFor = Signature();

            string title;
            float height;

            switch (site.State)
            {
                case SiteState.Ruin:
                    title = "Ruined Building";
                    height = BuildRuinOptions();
                    break;
                case SiteState.Ordered:
                    title = $"{site.PendingDefinition.displayName} (ordered)";
                    height = BuildPending("Awaiting the trooper's hands", () => site.CancelOrder(), "Cancel order (refund)");
                    break;
                default:
                    title = site.Definition.displayName + (site.Upgrade != UpgradePath.None ? $": {site.Definition.GetUpgrade(site.Upgrade).displayName}" : "");
                    if (site.PendingUpgrade != UpgradePath.None)
                        height = BuildPending($"Upgrading to {site.Definition.GetUpgrade(site.PendingUpgrade).displayName}", () => site.CancelUpgrade(), "Cancel upgrade (refund)");
                    else if (site.CanUpgrade)
                        height = BuildUpgradeOptions();
                    else
                        height = BuildInfo();
                    break;
            }

            UIFactory.Panel(content, "Panel", new Vector2(Width, height));
            UIFactory.Text(content, title, 0.03f, Palette.UIAccent, new Vector3(0, height * 0.5f - 0.035f, 0), Width - 0.08f);
            UIFactory.Button(content, "X", new Vector2(0.045f, 0.045f), new Vector3(Width * 0.5f - 0.035f, height * 0.5f - 0.035f, 0), Hide);
            status = UIFactory.Text(content, "", 0.02f, Palette.UIText, new Vector3(0, height * 0.5f - 0.07f, 0), Width - 0.06f);
            Refresh();
        }

        private float BuildRuinOptions()
        {
            var towers = Game.Database.towers;
            int rows = Mathf.CeilToInt(towers.Count / 2f);
            float height = 0.12f + rows * 0.072f + 0.02f;
            float top = height * 0.5f - 0.125f;
            for (int i = 0; i < towers.Count; i++)
            {
                var tower = towers[i];
                float x = (i % 2 == 0 ? -1f : 1f) * (Width * 0.25f);
                float y = top - (i / 2) * 0.072f;
                var button = UIFactory.Button(content, $"{tower.displayName}\n<size=70%><color=#F2C060>{tower.cost} gold</color></size>",
                    new Vector2(Width * 0.47f, 0.062f), new Vector3(x, y, 0), () =>
                    {
                        if (site.TryOrder(tower) && !onPlatform) Hide();
                    });
                button.Label.fontSize = 0.022f * UIFactory.TextScale;
                costButtons.Add((button, tower.cost));
            }
            return height;
        }

        private float BuildUpgradeOptions()
        {
            const float height = 0.36f;
            int cost = Game.Balance.upgradeCost;
            AddUpgradeButton(UpgradePath.A, new Vector3(0, 0.03f, 0), cost);
            AddUpgradeButton(UpgradePath.B, new Vector3(0, -0.07f, 0), cost);
            UIFactory.Text(content, MoveHint, 0.017f, Palette.UITextDim, new Vector3(0, -0.145f, 0), Width - 0.06f);
            return height;
        }

        private void AddUpgradeButton(UpgradePath path, Vector3 position, int cost)
        {
            var upgrade = site.Definition.GetUpgrade(path);
            var button = UIFactory.Button(content,
                $"{upgrade.displayName}  <color=#F2C060>{cost}g</color>\n<size=65%>{upgrade.description}</size>",
                new Vector2(Width - 0.06f, 0.085f), position, () => site.TryOrderUpgrade(path));
            button.Label.fontSize = 0.022f * UIFactory.TextScale;
            costButtons.Add((button, cost));
        }

        private float BuildPending(string message, System.Action cancel, string cancelLabel)
        {
            const float height = 0.24f;
            UIFactory.Text(content, message, 0.022f, Palette.UIText, new Vector3(0, 0.0f, 0), Width - 0.06f);
            UIFactory.Button(content, cancelLabel, new Vector2(Width - 0.1f, 0.055f), new Vector3(0, -0.07f, 0), cancel);
            return height;
        }

        private float BuildInfo()
        {
            const float height = 0.2f;
            string description = site.Upgrade != UpgradePath.None ? site.Definition.GetUpgrade(site.Upgrade).description : site.Definition.description;
            UIFactory.Text(content, description, 0.019f, Palette.UIText, new Vector3(0, -0.01f, 0), Width - 0.06f);
            UIFactory.Text(content, MoveHint, 0.017f, Palette.UITextDim, new Vector3(0, -0.07f, 0), Width - 0.06f);
            return height;
        }

        private string MoveHint => onPlatform ? "Set the piece back on the board" : "Squeeze grip on the piece to move it";

        private void Update()
        {
            if (site == null) return;
            refreshTimer -= Time.unscaledDeltaTime;
            if (refreshTimer > 0f) return;
            refreshTimer = RefreshInterval;
            if (Signature() != builtFor) Rebuild();
            else Refresh();
        }

        private void Refresh()
        {
            foreach (var (button, cost) in costButtons)
                button.SetInteractable(Game.Economy.CanAfford(cost));

            string text = $"<color=#F2C060>Treasury {Game.Economy.Gold} gold</color>";
            if (site.IsBuilt)
                text += $"   Health {Mathf.CeilToInt(site.Health.Current)}/{Mathf.CeilToInt(site.Health.Max)}";
            if (site.AwaitsTrooper) text += $"   Built {Mathf.RoundToInt(site.Progress * 100)}%";
            if (site.IsBuilt && site.StartupRemaining > 0f) text += "   Starting up...";
            status.text = text;
        }
    }
}
