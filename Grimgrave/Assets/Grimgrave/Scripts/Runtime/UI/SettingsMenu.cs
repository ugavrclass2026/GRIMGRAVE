using System;
using System.Collections.Generic;
using Grimgrave.Core;
using Grimgrave.Visuals;
using Grimgrave.XR;
using UnityEngine;

namespace Grimgrave.UI
{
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
        private UIButton piecesButton;

        public bool IsOpen => gameObject.activeSelf;
        public event Action<bool> OpenChanged;

        public sealed class Options
        {
            public bool InGame;
            public PlayerRole? Role;
            public Action Calibrate;
            public Action Recenter;
            public Action AlignBoard;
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
                rows.Add((parent, y) => menu.piecesButton = UIFactory.Button(parent, PiecesLabel(), new Vector2(Width - 0.12f, 0.06f),
                    new Vector3(0, y, 0), () =>
                    {
                        GameSettings.PhysicalPieces = !GameSettings.PhysicalPieces;
                        menu.piecesButton.SetLabel(PiecesLabel());
                    }));
                rows.Add((parent, y) => UIFactory.Button(parent, "Align map to board", new Vector2(Width - 0.12f, 0.06f),
                    new Vector3(0, y, 0), () => options.AlignBoard?.Invoke()));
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

        private static string PiecesLabel() => GameSettings.PhysicalPieces ? "Physical pieces: On" : "Physical pieces: Off";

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
}
