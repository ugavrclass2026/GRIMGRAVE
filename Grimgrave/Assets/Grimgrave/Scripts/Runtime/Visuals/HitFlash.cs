using UnityEngine;

namespace Grimgrave.Visuals
{
    /// <summary>
    /// Briefly flashes every renderer under an object when it takes damage.
    /// </summary>
    public sealed class HitFlash : MonoBehaviour
    {
        private static readonly int FlashId = Shader.PropertyToID("_Flash");
        private const float Duration = 0.12f;

        private Renderer[] renderers;
        private MaterialPropertyBlock block;
        private float remaining;

        private void Awake()
        {
            Refresh();
        }

        public void Refresh()
        {
            renderers = GetComponentsInChildren<Renderer>();
            block ??= new MaterialPropertyBlock();
        }

        public void Flash()
        {
            if (!enabled) return;
            remaining = Duration;
            Apply(1f);
        }

        private void Update()
        {
            if (remaining <= 0f) return;
            remaining -= Time.deltaTime;
            if (remaining <= 0f)
            {
                foreach (var r in renderers)
                    if (r != null) r.SetPropertyBlock(null);
            }
            else
            {
                Apply(remaining / Duration);
            }
        }

        private void Apply(float amount)
        {
            block.SetFloat(FlashId, amount * 0.75f);
            foreach (var r in renderers)
                if (r != null) r.SetPropertyBlock(block);
        }
    }
}
