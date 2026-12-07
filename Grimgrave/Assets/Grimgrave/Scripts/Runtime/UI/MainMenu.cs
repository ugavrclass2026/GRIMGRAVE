using System;
using Grimgrave.Core;
using Grimgrave.Net;
using Grimgrave.Visuals;
using TMPro;
using UnityEngine;

namespace Grimgrave.UI
{
    /// <summary>The title screen: choose a role. Offline, an AI companion plays the other one; online, the partner does.</summary>
    public sealed class MainMenu : MonoBehaviour
    {
        public static MainMenu Create(Transform anchor, SettingsMenu settings)
        {
            var go = new GameObject("Main Menu") { layer = Layers.UI };
            go.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
            var menu = go.AddComponent<MainMenu>();
            const float width = 0.95f, height = 0.68f;
            UIFactory.Panel(go.transform, "Panel", new Vector2(width, height));

            UIFactory.Text(go.transform, "GRIMGRAVE", 0.11f, Palette.UIAccent, new Vector3(0, 0.25f, 0), width);
            UIFactory.Text(go.transform, "Hold the chapel until dawn never comes", 0.028f, Palette.UITextDim, new Vector3(0, 0.17f, 0), width);

            menu.commanderCard = RoleCard(go.transform, new Vector3(-0.22f, 0.0f, 0), "WATCHER",
                "Seated at the war table.\nOrder towers, move them,\nand guide your keeper.", () => menu.Choose(PlayerRole.Commander));
            menu.trooperCard = RoleCard(go.transform, new Vector3(0.22f, 0.0f, 0), "KEEPER",
                "Boots in the graveyard.\nFight, build, repair,\nand answer the call.", () => menu.Choose(PlayerRole.Trooper));

            menu.status = UIFactory.Text(go.transform, OfflineText, 0.024f, Palette.UITextDim, new Vector3(0, -0.18f, 0), width);
            UIFactory.Button(go.transform, "Settings", new Vector2(0.2f, 0.055f), new Vector3(-0.23f, -0.26f, 0), settings.Open);
            menu.onlineButton = UIFactory.Button(go.transform, "Online: Off", new Vector2(0.2f, 0.055f), new Vector3(0f, -0.26f, 0), menu.ToggleOnline);
            UIFactory.Button(go.transform, "Quit", new Vector2(0.2f, 0.055f), new Vector3(0.23f, -0.26f, 0), Application.Quit);
            menu.RefreshOnline();
            return menu;
        }

        private const string OfflineText = "The other role is played by an AI companion.";

        private TextMeshPro status;
        private UIButton onlineButton;
        private NetSession session;
        private UIButton commanderCard;
        private UIButton trooperCard;

        /// <summary>Offline, a role starts the match with an AI partner. Online, it waits for the other player.</summary>
        private void Choose(PlayerRole role)
        {
            if (session == null) GameSession.StartGame(role);
            else session.ChooseRole(role);
        }

        private void ToggleOnline()
        {
            if (session == null)
            {
                NetSession.GoOnline();
                AttachSession(NetSession.Instance);
            }
            else
            {
                NetSession.GoOffline();
                AttachSession(null);
            }
        }

        private void RefreshOnline() => AttachSession(NetSession.Instance);

        private void AttachSession(NetSession value)
        {
            if (session != null) session.Changed -= RefreshStatus;
            session = value;
            if (session != null) session.Changed += RefreshStatus;
            onlineButton.SetLabel(session != null ? "Online: On" : "Online: Off");
            RefreshStatus();
        }

        private void RefreshStatus()
        {
            if (status != null) status.text = session != null ? session.Describe() : OfflineText;
            RefreshCard(commanderCard, PlayerRole.Commander, "WATCHER");
            RefreshCard(trooperCard, PlayerRole.Trooper, "KEEPER");
        }

        /// <summary>Online, the role the partner already holds is greyed out and can't be picked.</summary>
        private void RefreshCard(UIButton card, PlayerRole role, string title)
        {
            if (card == null) return;
            bool takenByPartner = session != null && session.PartnerRole == role && session.ChosenRole != role;
            card.SetInteractable(!takenByPartner);
            card.SetLabel(takenByPartner ? "TAKEN" : title);
        }

        private void OnDestroy()
        {
            if (session != null) session.Changed -= RefreshStatus;
        }

        private static UIButton RoleCard(Transform parent, Vector3 position, string title, string description, Action onChoose)
        {
            var button = UIFactory.Button(parent, title, new Vector2(0.4f, 0.26f), position, onChoose);
            button.Label.fontSize = 0.05f * UIFactory.TextScale;
            UIFactory.FitInto(button.Label, new Vector2(0.36f, 0.07f));
            button.Label.transform.localPosition = new Vector3(0, 0.08f, -UIFactory.Depth * 2.2f);
            var text = UIFactory.Text(button.transform, description, 0.021f, Palette.UIText, new Vector3(0, -0.035f, -UIFactory.Depth * 1.6f), 0.38f);
            text.alignment = TextAlignmentOptions.Center;
            return button;
        }
    }
}
