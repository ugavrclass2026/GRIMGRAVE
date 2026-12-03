using System;
using Grimgrave.Core;
using UnityEngine;

namespace Grimgrave.Trailer
{
    /// <summary>One scripted trailer shot: what to stage, how long to let it settle, and how the camera moves.</summary>
    public sealed class Shot
    {
        public string Name;
        public PlayerRole Role = PlayerRole.Trooper;
        /// <summary>Length of the recorded clip in seconds of footage.</summary>
        public float Duration = 6f;
        /// <summary>Game time simulated (unrecorded) after staging, so action is underway when recording starts.</summary>
        public float Warmup = 0.5f;
        public float FieldOfView = 50f;
        /// <summary>Handheld camera wobble, 0 for locked-off.</summary>
        public float Shake = 0.15f;
        /// <summary>Game speed while recording; below 1 for slow motion.</summary>
        public float TimeScale = 1f;
        /// <summary>Record from the player's own eyes instead of a free camera.</summary>
        public bool FirstPerson;
        /// <summary>Post-exposure in stops; below zero picks a default for the role (the moonlit field needs a lift).</summary>
        public float Exposure = -1f;

        /// <summary>Called once the shot's scene is ready.</summary>
        public Action<ShotContext> Setup;
        /// <summary>Called every recorded frame to move the camera and trigger scripted beats.</summary>
        public Action<ShotContext> Tick;
    }

    /// <summary>Per-shot state handed to staging and camera code.</summary>
    public sealed class ShotContext
    {
        public Camera Camera;
        public PovDriver Pov;
        public Shot Shot;
        /// <summary>Seconds of footage recorded so far.</summary>
        public float Time;
        public float PreviousTime = -1f;
        /// <summary>Normalised progress through the shot, 0 to 1.</summary>
        public float T => Mathf.Clamp01(Time / Shot.Duration);
        /// <summary>Extra camera shake added for one frame (impacts, footsteps).</summary>
        public float Jolt;

        /// <summary>Runs <paramref name="action"/> once, on the frame the footage passes <paramref name="seconds"/>.</summary>
        public void At(float seconds, Action action)
        {
            if (PreviousTime < seconds && Time >= seconds) action();
        }

        public void LookFrom(Vector3 position, Vector3 target)
        {
            Camera.transform.position = position;
            Camera.transform.rotation = Quaternion.LookRotation(target - position, Vector3.up);
        }
    }

    /// <summary>Camera move helpers.</summary>
    public static class Cam
    {
        public static float Ease(float t) => t * t * (3f - 2f * t);

        public static float EaseOut(float t) => 1f - (1f - t) * (1f - t);

        /// <summary>Glides between two framings.</summary>
        public static void Dolly(ShotContext c, Vector3 from, Vector3 to, Vector3 lookFrom, Vector3 lookTo, bool eased = true)
        {
            float t = eased ? Ease(c.T) : c.T;
            c.LookFrom(Vector3.Lerp(from, to, t), Vector3.Lerp(lookFrom, lookTo, t));
        }

        /// <summary>Circles a point while looking at it.</summary>
        public static void Orbit(ShotContext c, Vector3 center, float radius, float height, float fromDegrees, float toDegrees,
            Vector3 lookOffset = default, bool eased = true)
        {
            float t = eased ? Ease(c.T) : c.T;
            float angle = Mathf.Lerp(fromDegrees, toDegrees, t) * Mathf.Deg2Rad;
            Vector3 position = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius + Vector3.up * height;
            c.LookFrom(position, center + lookOffset);
        }

        /// <summary>Smoothly chases a moving point.</summary>
        public static void Chase(ShotContext c, Vector3 desiredPosition, Vector3 lookAt, float smoothing = 4f)
        {
            var transform = c.Camera.transform;
            float k = c.Time <= 0f ? 1f : 1f - Mathf.Exp(-smoothing / 60f);
            transform.position = Vector3.Lerp(transform.position, desiredPosition, k);
            var look = Quaternion.LookRotation(lookAt - transform.position, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, k);
        }
    }
}
