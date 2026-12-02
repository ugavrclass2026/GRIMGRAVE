using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;
using UnityEngine.Rendering;

namespace Grimgrave.World
{
    /// <summary>
    /// Moonlight, fog, sky and ambient colour for each setting, plus the moonstone idol's creeping darkness.
    /// </summary>
    public sealed class EnvironmentController : MonoBehaviour
    {
        public enum Mood
        {
            Graveyard,
            StrategyRoom,
            Menu
        }

        private static readonly int AmbientSkyId = Shader.PropertyToID("_GrimAmbientSky");
        private static readonly int AmbientGroundId = Shader.PropertyToID("_GrimAmbientGround");

        public static EnvironmentController Instance { get; private set; }

        private Light moon;
        private float baseDensity;
        private Color baseFog;
        private Color baseSky;
        private Color baseGround;
        private float darkness;
        private float darknessTarget;

        public static EnvironmentController Create(Mood mood)
        {
            var go = new GameObject("Environment");
            var controller = go.AddComponent<EnvironmentController>();
            Instance = controller;
            controller.Apply(mood);
            return controller;
        }

        private void Apply(Mood mood)
        {
            moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.transform.SetParent(transform, false);
            moon.type = LightType.Directional;
            moon.shadows = LightShadows.None;
            moon.transform.rotation = Quaternion.LookRotation(-new Vector3(0.3f, 0.45f, 0.85f));
            RenderSettings.sun = moon;

            RenderSettings.skybox = VisualFactory.Assets.sky;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;

            switch (mood)
            {
                case Mood.StrategyRoom:
                    moon.color = new Color(0.5f, 0.58f, 0.85f);
                    moon.intensity = 0.12f;
                    baseFog = new Color(0.06f, 0.045f, 0.04f);
                    baseDensity = 0.04f;
                    baseSky = new Color(0.16f, 0.12f, 0.12f);
                    baseGround = new Color(0.08f, 0.05f, 0.04f);
                    break;
                case Mood.Menu:
                    moon.color = new Color(0.55f, 0.62f, 0.9f);
                    moon.intensity = 0.55f;
                    baseFog = new Color(0.1f, 0.11f, 0.15f);
                    baseDensity = 0.06f;
                    baseSky = new Color(0.16f, 0.18f, 0.26f);
                    baseGround = new Color(0.07f, 0.06f, 0.07f);
                    break;
                default:
                    moon.color = new Color(0.55f, 0.62f, 0.9f);
                    moon.intensity = 0.6f;
                    baseFog = new Color(0.1f, 0.11f, 0.15f);
                    baseDensity = 0.028f;
                    baseSky = new Color(0.17f, 0.19f, 0.27f);
                    baseGround = new Color(0.07f, 0.06f, 0.07f);
                    break;
            }
            RenderSettings.ambientLight = baseSky;
            UpdateGlobals();
        }

        /// <summary>The trooper's view darkens while a moonstone idol stands.</summary>
        public void SetDarkness(bool active) => darknessTarget = active ? 1f : 0f;

        private void Update()
        {
            if (Mathf.Approximately(darkness, darknessTarget)) return;
            darkness = Mathf.MoveTowards(darkness, darknessTarget, Time.deltaTime * 0.35f);
            UpdateGlobals();
        }

        private void UpdateGlobals()
        {
            RenderSettings.fogColor = Color.Lerp(baseFog, new Color(0.01f, 0.01f, 0.02f), darkness);
            RenderSettings.fogDensity = Mathf.Lerp(baseDensity, 0.16f, darkness);
            Shader.SetGlobalColor(AmbientSkyId, Color.Lerp(baseSky, baseSky * 0.25f, darkness));
            Shader.SetGlobalColor(AmbientGroundId, Color.Lerp(baseGround, baseGround * 0.25f, darkness));
            if (moon != null) moon.enabled = darkness < 0.95f;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
