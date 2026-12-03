using UnityEngine;

namespace Grimgrave.World
{
    /// <summary>Makes a light gutter like a candle.</summary>
    public sealed class LightFlicker : MonoBehaviour
    {
        private Light target;
        private float baseIntensity;
        private float seed;

        private void Awake()
        {
            target = GetComponent<Light>();
            baseIntensity = target.intensity;
            seed = Random.value * 100f;
        }

        private void Update()
        {
            float flicker = Mathf.PerlinNoise(seed, Time.time * 3.5f);
            target.intensity = baseIntensity * (0.75f + flicker * 0.4f);
        }
    }
}
