using System;
using Grimgrave.Core;
using Grimgrave.Visuals;
using Grimgrave.XR;
using UnityEngine;

namespace Grimgrave.UI
{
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

            UIButton retry = null;
            retry = UIFactory.Button(go.transform, "Rise again", new Vector2(0.28f, 0.07f), new Vector3(-0.16f, -0.18f, 0), () =>
            {
                // Online the restart waits for the Keeper's machine, so show that the press was heard.
                retry.SetInteractable(false);
                retry.SetLabel("Restarting...");
                GameSession.Retry();
            });
            UIFactory.Button(go.transform, "Main menu", new Vector2(0.28f, 0.07f), new Vector3(0.16f, -0.18f, 0), GameSession.ReturnToMenu);

            MenuPlacement.Centered(go.transform, rig, 0.9f, 0.05f);
            return menu;
        }
    }
}
