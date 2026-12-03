using UnityEngine;

namespace Grimgrave.Visuals
{
    /// <summary>Expands and fades a ring once, then removes it.</summary>
    public sealed class RingPulse : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        private float radius;
        private float duration;
        private float age;
        private Color color;
        private MaterialPropertyBlock block;
        private MeshRenderer meshRenderer;

        public void Play(float targetRadius, Color tint, float seconds)
        {
            radius = targetRadius;
            duration = seconds;
            color = tint;
            block = new MaterialPropertyBlock();
            meshRenderer = GetComponent<MeshRenderer>();
            Update();
        }

        private void Update()
        {
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / duration);
            transform.localScale = Vector3.one * Mathf.Lerp(radius * 0.2f, radius, Mathf.Sqrt(t));
            block.SetColor(ColorId, new Color(color.r, color.g, color.b, (1f - t) * 0.8f));
            meshRenderer.SetPropertyBlock(block);
            if (t >= 1f) Destroy(gameObject);
        }
    }
}
