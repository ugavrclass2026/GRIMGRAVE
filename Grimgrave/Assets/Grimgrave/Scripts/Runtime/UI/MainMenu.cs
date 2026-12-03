using System;
using Grimgrave.Core;
using Grimgrave.Visuals;
using TMPro;
using UnityEngine;

namespace Grimgrave.UI
{
    /// <summary>The title screen: choose a role. The other role is played by an AI companion for now.</summary>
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

            RoleCard(go.transform, new Vector3(-0.22f, 0.0f, 0), "COMMANDER",
                "Seated at the war table.\nOrder towers, move them,\nand guide your trooper.", () => GameSession.StartGame(PlayerRole.Commander));
            RoleCard(go.transform, new Vector3(0.22f, 0.0f, 0), "TROOPER",
                "Boots in the graveyard.\nFight, build, repair,\nand answer the call.", () => GameSession.StartGame(PlayerRole.Trooper));

            UIFactory.Text(go.transform, "The other role is played by an AI companion.", 0.024f, Palette.UITextDim, new Vector3(0, -0.18f, 0), width);
            UIFactory.Button(go.transform, "Settings", new Vector2(0.2f, 0.055f), new Vector3(-0.12f, -0.26f, 0), settings.Open);
            UIFactory.Button(go.transform, "Quit", new Vector2(0.2f, 0.055f), new Vector3(0.12f, -0.26f, 0), Application.Quit);
            return menu;
        }

        private static void RoleCard(Transform parent, Vector3 position, string title, string description, Action onChoose)
        {
            var button = UIFactory.Button(parent, title, new Vector2(0.4f, 0.26f), position, onChoose);
            button.Label.fontSize = 0.05f * UIFactory.TextScale;
            button.Label.transform.localPosition = new Vector3(0, 0.08f, -UIFactory.Depth * 2.2f);
            var text = UIFactory.Text(button.transform, description, 0.021f, Palette.UIText, new Vector3(0, -0.035f, -UIFactory.Depth * 1.6f), 0.38f);
            text.alignment = TextAlignmentOptions.Center;
        }
    }
}
