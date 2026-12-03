using UnityEngine;

namespace Grimgrave.Audio
{
    /// <summary>
    /// Distant crows calling from the treeline now and then, placed around the listener.
    /// </summary>
    public sealed class Soundscape : MonoBehaviour
    {
        private const float MinimumGap = 9f;
        private const float MaximumGap = 22f;

        private float timer;

        private void Start()
        {
            timer = Random.Range(3f, MaximumGap);
        }

        private void Update()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = Random.Range(MinimumGap, MaximumGap);

            var listener = Camera.main;
            if (listener == null) return;
            Vector3 direction = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            Vector3 position = listener.transform.position + direction * Random.Range(18f, 30f) + Vector3.up * Random.Range(6f, 12f);
            SoundPlayer.PlayAt(SoundId.Crow, position, Random.Range(0.25f, 0.45f), Random.Range(0.85f, 1.1f));
        }
    }
}
