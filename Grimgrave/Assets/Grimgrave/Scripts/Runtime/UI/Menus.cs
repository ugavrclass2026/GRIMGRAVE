using System;
using System.Collections.Generic;
using Grimgrave.Core;
using Grimgrave.Visuals;
using Grimgrave.XR;
using TMPro;
using UnityEngine;

namespace Grimgrave.UI
{
    /// <summary>Shared placement helper for menus that appear in front of the player.</summary>
    public static class MenuPlacement
    {
        public static void InFrontOf(Transform menu, XRRig rig, float distance = 0.75f, float drop = 0.12f)
        {
            Vector3 forward = rig.FlatForward;
            menu.position = rig.Head.position + forward * distance + Vector3.down * drop;
            menu.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }
    }

    /// <summary>
    /// The pause/settings menu, opened with the menu button. Everyone can set the volume; the commander can
    /// match the table height and position to their real table, and the trooper can switch weapon hands.
    /// </summary>
    public sealed class SettingsMenu : MonoBehaviour
    {
        private const float Width = 0.62f;
        private const float RowHeight = 0.085f;

        private XRRig rig;
        private UISlider tableSlider;
        private UIButton handButton;

        public bool IsOpen => gameObject.activeSelf;
        public event Action<bool> OpenChanged;

        public sealed class Options
        {
            public bool InGame;
            public PlayerRole? Role;
            public Action Calibrate;
            public Action Recenter;
        }

        public static SettingsMenu Create(XRRig rig, Options options)
        {
            var rows = new List<Action<Transform, float>>();
            var go = new GameObject("Settings Menu") { layer = Layers.UI };
            var menu = go.AddComponent<SettingsMenu>();
            menu.rig = rig;

            rows.Add((parent, y) => UIFactory.Slider(parent, "Volume", Width - 0.12f, new Vector3(0, y, 0), GameSettings.Volume,
                v => GameSettings.Volume = v, v => $"{Mathf.RoundToInt(v * 100)}%"));

            if (options.Role == PlayerRole.Commander)
            {
                rows.Add((parent, y) =>
                {
                    float range = GameSettings.MaxTableHeight - GameSettings.MinTableHeight;
                    menu.tableSlider = UIFactory.Slider(parent, "Table height", Width - 0.12f, new Vector3(0, y, 0),
                        (GameSettings.TableHeight - GameSettings.MinTableHeight) / range,
                        v => GameSettings.TableHeight = GameSettings.MinTableHeight + v * range,
                        v => $"{(GameSettings.MinTableHeight + v * range) * 100f:0} cm");
                });
                rows.Add((parent, y) => UIFactory.Button(parent, "Calibrate: touch the table", new Vector2(Width - 0.12f, 0.06f),
                    new Vector3(0, y, 0), () => options.Calibrate?.Invoke()));
                rows.Add((parent, y) => UIFactory.Button(parent, "Recenter table", new Vector2(Width - 0.12f, 0.06f),
                    new Vector3(0, y, 0), () => options.Recenter?.Invoke()));
            }

            if (options.Role != PlayerRole.Commander)
            {
                rows.Add((parent, y) => menu.handButton = UIFactory.Button(parent, HandLabel(), new Vector2(Width - 0.12f, 0.06f),
                    new Vector3(0, y, 0), () =>
                    {
                        GameSettings.LeftHanded = !GameSettings.LeftHanded;
                        menu.handButton.SetLabel(HandLabel());
                    }));
            }

            if (options.InGame)
            {
                rows.Add((parent, y) => UIFactory.Button(parent, "Resume", new Vector2(Width - 0.12f, 0.06f), new Vector3(0, y, 0), menu.Close));
                rows.Add((parent, y) => UIFactory.Button(parent, "Abandon to main menu", new Vector2(Width - 0.12f, 0.06f),
                    new Vector3(0, y, 0), GameSession.ReturnToMenu));
            }
            else
            {
                rows.Add((parent, y) => UIFactory.Button(parent, "Close", new Vector2(Width - 0.12f, 0.06f), new Vector3(0, y, 0), menu.Close));
            }

            float height = 0.13f + rows.Count * RowHeight;
            UIFactory.Panel(go.transform, "Panel", new Vector2(Width, height));
            UIFactory.Text(go.transform, "SETTINGS", 0.045f, Palette.UIAccent, new Vector3(0, height * 0.5f - 0.05f, 0), Width);
            float top = height * 0.5f - 0.12f;
            for (int i = 0; i < rows.Count; i++)
                rows[i](go.transform, top - i * RowHeight - (i == 0 ? 0.01f : 0f));

            go.SetActive(false);
            return menu;
        }

        private static string HandLabel() => GameSettings.LeftHanded ? "Weapon hand: Left" : "Weapon hand: Right";

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            if (tableSlider != null)
            {
                float range = GameSettings.MaxTableHeight - GameSettings.MinTableHeight;
                tableSlider.SetValue((GameSettings.TableHeight - GameSettings.MinTableHeight) / range, false);
            }
            MenuPlacement.InFrontOf(transform, rig);
            gameObject.SetActive(true);
            if (Game.Manager != null && Game.IsRunning) Game.Manager.SetPaused(true);
            OpenChanged?.Invoke(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            gameObject.SetActive(false);
            if (Game.Manager != null) Game.Manager.SetPaused(false);
            OpenChanged?.Invoke(false);
        }
    }

    /// <summary>Shown when the central tower falls: the night's tally and a choice to try again.</summary>
    public sealed class GameOverMenu : MonoBehaviour
    {
        public static GameOverMenu Create(XRRig rig)
        {
            var go = new GameObject("Game Over") { layer = Layers.UI };
            var menu = go.AddComponent<GameOverMenu>();
            const float width = 0.7f, height = 0.52f;
            UIFactory.Panel(go.transform, "Panel", new Vector2(width, height));
            UIFactory.Text(go.transform, "THE CHAPEL HAS FALLEN", 0.04f, new Color(0.85f, 0.2f, 0.18f), new Vector3(0, 0.2f, 0), width);

            var manager = Game.Manager;
            TimeSpan time = TimeSpan.FromSeconds(manager.ElapsedTime);
            string stats =
                $"Waves survived   <color=#F2C060>{manager.WavesSurvived}</color>\n" +
                $"Enemies slain   <color=#F2C060>{manager.Kills}</color>\n" +
                $"Time endured   <color=#F2C060>{(int)time.TotalMinutes}:{time.Seconds:00}</color>";
            UIFactory.Text(go.transform, stats, 0.032f, Palette.UIText, new Vector3(0, 0.07f, 0), width * 0.9f);
            UIFactory.Text(go.transform, $"SCORE  {manager.Score}", 0.05f, Palette.UIAccent, new Vector3(0, -0.07f, 0), width);

            UIFactory.Button(go.transform, "Rise again", new Vector2(0.28f, 0.07f), new Vector3(-0.16f, -0.18f, 0), GameSession.Retry);
            UIFactory.Button(go.transform, "Main menu", new Vector2(0.28f, 0.07f), new Vector3(0.16f, -0.18f, 0), GameSession.ReturnToMenu);

            MenuPlacement.InFrontOf(go.transform, rig, 0.9f, 0.05f);
            return menu;
        }
    }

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
