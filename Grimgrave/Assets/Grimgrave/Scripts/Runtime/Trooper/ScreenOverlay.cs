using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.Trooper
{
    /// <summary>
    /// Full-view tints drawn on a sphere around the head: red flashes when hurt, a quick blink on teleport,
    /// near-black while dead, and a dark vignette while a moonstone idol stands.
    /// </summary>
    public sealed class ScreenOverlay : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");

        private Material material;
        private MeshRenderer sphere;
        private float hurt;
        private float blink;
        private float deathTarget;
        private float death;
        private float darkness;
        private float darknessTarget;

        public static ScreenOverlay Create(Transform head)
        {
            var go = VisualFactory.CreateMesh("Screen Overlay", ModelLibrary.UnitSphere(), head);
            go.transform.localScale = Vector3.one * 0.5f;
            var overlay = go.AddComponent<ScreenOverlay>();
            overlay.material = new Material(VisualFactory.Assets.unlitTransparent) { name = "Screen Overlay", renderQueue = 4000 };
            overlay.material.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Front);
            overlay.material.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);
            overlay.material.SetFloat("_ZWrite", 0f);
            overlay.sphere = go.GetComponent<MeshRenderer>();
            overlay.sphere.sharedMaterial = overlay.material;
            overlay.Apply();
            return overlay;
        }

        public void Hurt(float amount) => hurt = Mathf.Clamp01(hurt + amount);
        public void Blink() => blink = 1f;
        public void SetDead(bool dead) => deathTarget = dead ? 0.88f : 0f;
        public void SetDarkness(bool dark) => darknessTarget = dark ? 0.45f : 0f;

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            hurt = Mathf.MoveTowards(hurt, 0f, dt * 1.8f);
            blink = Mathf.MoveTowards(blink, 0f, dt * 6f);
            death = Mathf.MoveTowards(death, deathTarget, dt * 0.8f);
            darkness = Mathf.MoveTowards(darkness, darknessTarget, dt * 0.4f);
            Apply();
        }

        private void Apply()
        {
            float black = Mathf.Max(blink, Mathf.Max(death, darkness));
            float red = hurt * 0.45f;
            float alpha = Mathf.Clamp01(black + red);
            sphere.enabled = alpha > 0.001f;
            if (!sphere.enabled) return;
            Color tint = Color.Lerp(new Color(0.01f, 0.0f, 0.02f), new Color(0.5f, 0.02f, 0.02f), red / Mathf.Max(alpha, 0.001f));
            tint.a = alpha;
            material.SetColor(ColorId, tint);
        }
    }
}
