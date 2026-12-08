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
        private const float Width = 0.5f;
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
            MenuPlacement.KeepAboveMinimum(transform); // a tall sheet rises instead of sinking into the table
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
            if (content != null)
            {
                content.gameObject.SetActive(false);
                content.SetParent(null, false); // out of the way at once, so it isn't measured with the new sheet
                Destroy(content.gameObject);
            }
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
                    height = BuildPending("Awaiting the keeper's hands", () => site.CancelOrder(), "Cancel order (refund)");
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
            UIFactory.FitInto(UIFactory.Text(content, title, 0.03f, Palette.UIAccent, new Vector3(0, height * 0.5f - HeaderTitle, 0)),
                new Vector2(Width - 0.14f, 0.045f));
            UIFactory.Button(content, "X", new Vector2(0.045f, 0.045f), new Vector3(Width * 0.5f - 0.035f, height * 0.5f - 0.035f, 0), Hide);
            status = UIFactory.FitInto(UIFactory.Text(content, "", 0.019f, Palette.UIText, new Vector3(0, height * 0.5f - HeaderStatus, 0)),
                new Vector2(Width - 0.06f, 0.03f));
            Refresh();
        }

        // Header: title, then the treasury/health line; the body starts below it.
        private const float HeaderTitle = 0.035f;
        private const float HeaderStatus = 0.072f;
        private const float BodyTop = 0.1f;
        private const float Footer = 0.05f;

        private float BuildRuinOptions()
        {
            const float rowHeight = 0.104f;
            const float buttonHeight = 0.094f;
            var towers = Game.Database.towers;
            int rows = Mathf.CeilToInt(towers.Count / 2f);
            float height = BodyTop + rows * rowHeight + 0.02f;
            float top = height * 0.5f - BodyTop - buttonHeight * 0.5f;
            for (int i = 0; i < towers.Count; i++)
            {
                var tower = towers[i];
                float x = (i % 2 == 0 ? -1f : 1f) * (Width * 0.25f);
                float y = top - (i / 2) * rowHeight;
                var button = UIFactory.Button(content,
                    $"{tower.displayName}\n<size=68%><color=#D8CCB4>{Summary(tower.type)}</color></size>\n<size=72%><color=#F2C060>{tower.cost} gold</color></size>",
                    new Vector2(Width * 0.47f, buttonHeight), new Vector3(x, y, 0), () =>
                    {
                        if (site.TryOrder(tower) && !onPlatform) Hide();
                    });
                button.SetLabelHeight(0.02f);
                costButtons.Add((button, tower.cost));
            }
            return height;
        }

        /// <summary>A few words on what each tower does, for the build choices.</summary>
        private static string Summary(TowerType type)
        {
            switch (type)
            {
                case TowerType.ArcherOutpost: return "Long-range arrows";
                case TowerType.WallOutpost: return "Walls to block paths";
                case TowerType.TarFlinger: return "Slows; 3x fire damage";
                case TowerType.Scorcher: return "Burns nearby crowds";
                case TowerType.GoldMine: return "More gold income";
                case TowerType.Barrack: return "Keeper weapon stop";
                case TowerType.HolyFountain: return "Sears all close foes";
                case TowerType.Executor: return "Slays the toughest";
                default: return "";
            }
        }

        private float BuildUpgradeOptions()
        {
            const float buttonHeight = 0.12f;
            const float gap = 0.016f;
            float height = BodyTop + buttonHeight * 2f + gap + Footer + 0.01f;
            float top = height * 0.5f - BodyTop;
            int cost = Game.Balance.upgradeCost;
            AddUpgradeButton(UpgradePath.A, new Vector3(0, top - buttonHeight * 0.5f, 0), buttonHeight, cost);
            AddUpgradeButton(UpgradePath.B, new Vector3(0, top - buttonHeight * 1.5f - gap, 0), buttonHeight, cost);
            AddFooter(height, MoveHint);
            return height;
        }

        private void AddUpgradeButton(UpgradePath path, Vector3 position, float buttonHeight, int cost)
        {
            var upgrade = site.Definition.GetUpgrade(path);
            var button = UIFactory.Button(content,
                $"{upgrade.displayName}  <color=#F2C060>{cost} gold</color>\n<size=72%>{upgrade.description}</size>",
                new Vector2(Width - 0.06f, buttonHeight), position, () => site.TryOrderUpgrade(path));
            button.SetLabelHeight(0.021f);
            costButtons.Add((button, cost));
        }

        private float BuildPending(string message, System.Action cancel, string cancelLabel)
        {
            const float messageHeight = 0.06f;
            const float buttonHeight = 0.055f;
            float height = BodyTop + messageHeight + 0.02f + buttonHeight + 0.03f;
            float top = height * 0.5f - BodyTop;
            UIFactory.FitInto(UIFactory.Text(content, message, 0.021f, Palette.UIText, new Vector3(0, top - messageHeight * 0.5f, 0)),
                new Vector2(Width - 0.06f, messageHeight));
            UIFactory.Button(content, cancelLabel, new Vector2(Width - 0.1f, buttonHeight),
                new Vector3(0, top - messageHeight - 0.02f - buttonHeight * 0.5f, 0), cancel);
            return height;
        }

        private float BuildInfo()
        {
            const float descriptionHeight = 0.09f;
            float height = BodyTop + descriptionHeight + Footer + 0.01f;
            float top = height * 0.5f - BodyTop;
            string description = site.Upgrade != UpgradePath.None ? site.Definition.GetUpgrade(site.Upgrade).description : site.Definition.description;
            UIFactory.FitInto(UIFactory.Text(content, description, 0.019f, Palette.UIText, new Vector3(0, top - descriptionHeight * 0.5f, 0),
                1f, TextAlignmentOptions.Top), new Vector2(Width - 0.06f, descriptionHeight));
            AddFooter(height, MoveHint);
            return height;
        }

        private void AddFooter(float height, string text)
        {
            UIFactory.FitInto(UIFactory.Text(content, text, 0.017f, Palette.UITextDim, new Vector3(0, -height * 0.5f + Footer * 0.55f, 0)),
                new Vector2(Width - 0.06f, 0.03f));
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
