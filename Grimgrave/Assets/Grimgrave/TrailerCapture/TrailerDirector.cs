using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.UI;
using Grimgrave.XR;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Grimgrave.Trailer
{
    /// <summary>
    /// Captures trailer footage. In play mode, call <c>TrailerDirector.Begin("A")</c> (shot-name prefixes, comma separated, or ""
    /// for every shot): each shot reloads the game in its role, stages its moment, warms up, then renders at a
    /// locked 60 fps to Grimgrave/Trailer as an MP4 with its sound effects plus a matching WAV. Ambient wind,
    /// crows and the hearth crackle are left out of the mix so only the meaningful sounds remain.
    /// Trailer tooling only: delete the TrailerCapture folder once the trailer is done.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class TrailerDirector : MonoBehaviour
    {
        public const int Width = 1920;
        public const int Height = 1080;
        public const int FrameRate = 60;

        private static readonly string OutputFolder = Path.GetFullPath("Trailer");

        private List<Shot> queue;
        private ShotContext context;
        private AudioTracker tracker;
        private bool recording;
        private int recordedFrames;
        private float shakeSeed;
        private ColorAdjustments grade;

        public static string Status { get; private set; } = "Idle";

        public static TrailerDirector Begin(string prefix)
        {
            var go = new GameObject("Trailer Director");
            DontDestroyOnLoad(go);
            var director = go.AddComponent<TrailerDirector>();
            var prefixes = prefix.Split(',');
            director.queue = ShotLibrary.All().Where(s => prefixes.Any(p => s.Name.StartsWith(p.Trim()))).ToList();
            director.StartCoroutine(director.Run());
            return director;
        }

        private IEnumerator Run()
        {
            Directory.CreateDirectory(OutputFolder);
            Time.captureFramerate = FrameRate;
            CreatePostProcessing();

            for (int i = 0; i < queue.Count; i++)
            {
                var shot = queue[i];
                Report($"Shot {i + 1}/{queue.Count}: {shot.Name}");
                yield return Record(shot);
            }

            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            Report($"DONE: {queue.Count} shots in {OutputFolder}");
            Destroy(gameObject);
        }

        private static void Report(string status)
        {
            Status = status;
            Debug.Log($"[Trailer] {status}");
            File.WriteAllText(Path.Combine(OutputFolder, "status.txt"), status);
            File.AppendAllText(Path.Combine(OutputFolder, "capture_log.txt"), status + "\n");
        }

        // ---- One shot ---------------------------------------------------------------------------

        private IEnumerator Record(Shot shot)
        {
            Time.timeScale = 1f;
            var previous = Game.Manager;
            GameSession.StartGame(shot.Role);
            yield return null;
            while (Game.Manager == null || Game.Manager == previous) yield return null;
            for (int i = 0; i < 3; i++) yield return null;

            var camera = PrepareScene(shot);
            float exposure = shot.Exposure >= 0f ? shot.Exposure : shot.Role == PlayerRole.Commander ? 0.15f : 0.7f;
            grade.postExposure.Override(exposure);
            context = new ShotContext { Camera = camera, Shot = shot };
            if (shot.FirstPerson) context.Pov = PovDriver.Attach(Object.FindAnyObjectByType<XRRig>());
            try
            {
                shot.Setup?.Invoke(context);
            }
            catch (System.Exception exception)
            {
                Report($"Setup failed for {shot.Name}: {exception.Message}");
            }

            int warmupFrames = Mathf.RoundToInt(shot.Warmup * FrameRate);
            for (int i = 0; i < warmupFrames; i++) yield return null;

            var recorder = new FrameRecorder(OutputFolder, shot.Name, Width, Height, FrameRate);
            tracker = new AudioTracker(shot.TimeScale);
            camera.targetTexture = recorder.Target;
            Time.timeScale = shot.TimeScale;
            recordedFrames = 0;
            shakeSeed = Random.value * 100f;
            recording = true;

            int totalFrames = Mathf.RoundToInt(shot.Duration * FrameRate);
            var endOfFrame = new WaitForEndOfFrame();
            while (recordedFrames < totalFrames)
            {
                yield return endOfFrame;
                recorder.Capture();
                recordedFrames++;
            }

            recording = false;
            camera.targetTexture = null;
            Time.timeScale = 1f;
            recorder.SetAudio(tracker.Mix(FrameRate));
            recorder.Finish();
            Report($"Finished {shot.Name}: {recorder.FrameCount} frames, {recorder.AudioSamples / 2} audio samples");
        }

        private void LateUpdate()
        {
            if (!recording || context == null) return;
            context.PreviousTime = context.Time;
            context.Time = recordedFrames / (float)FrameRate;
            context.Jolt = 0f;
            Stage.KeepAlive();
            if (context.Shot.FirstPerson) FollowHead();
            try
            {
                context.Shot.Tick?.Invoke(context);
            }
            catch (System.Exception exception)
            {
                if (context.PreviousTime < 0.02f) Report($"Tick failed for {context.Shot.Name}: {exception.Message}");
            }
            ApplyShake();
            tracker.Sample(context.Camera.transform);
        }

        private void FollowHead()
        {
            var head = context.Pov.Rig.Head;
            context.Camera.transform.SetPositionAndRotation(head.position, head.rotation);
        }

        /// <summary>Gentle handheld drift plus any one-frame jolts from impacts.</summary>
        private void ApplyShake()
        {
            float amount = context.Shot.Shake + context.Jolt;
            if (amount <= 0f) return;
            float t = context.Time * 0.9f + shakeSeed;
            var wobble = new Vector3(
                (Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2.2f,
                (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 2.2f,
                (Mathf.PerlinNoise(t, 5.1f) - 0.5f) * 1.2f) * amount;
            if (context.Jolt > 0f) wobble += Random.insideUnitSphere * context.Jolt * 1.5f;
            context.Camera.transform.rotation *= Quaternion.Euler(wobble);
        }

        // ---- Scene preparation ------------------------------------------------------------------

        private static Camera PrepareScene(Shot shot)
        {
            var rig = Object.FindAnyObjectByType<XRRig>();
            rig.Camera.enabled = false;
            rig.Camera.tag = "Untagged";
            var rigListener = rig.Camera.GetComponent<AudioListener>();
            if (rigListener != null) rigListener.enabled = false;

            if (!shot.FirstPerson)
            {
                foreach (var renderer in rig.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
                foreach (var pointer in Object.FindObjectsByType<UIPointer>()) pointer.enabled = false;
            }

            MuteAmbience();
            Stage.Calm();
            AudioListener.volume = 1f;

            var go = new GameObject("Trailer Camera") { tag = "MainCamera" };
            go.AddComponent<AudioListener>();
            var camera = go.AddComponent<Camera>();
            camera.cullingMask = rig.Camera.cullingMask;
            camera.fieldOfView = shot.FieldOfView;
            camera.nearClipPlane = shot.FirstPerson ? 0.02f : 0.05f;
            camera.farClipPlane = 300f;
            camera.clearFlags = CameraClearFlags.Skybox;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            camera.transform.SetPositionAndRotation(rig.Head.position, rig.Head.rotation);
            return camera;
        }

        /// <summary>Silences background ambience that would clash with music.</summary>
        private static void MuteAmbience()
        {
            foreach (var soundscape in Object.FindObjectsByType<Soundscape>()) Destroy(soundscape);
            foreach (var source in Object.FindObjectsByType<AudioSource>())
            {
                if (source.loop && (source.name.StartsWith("Wind") || source.name.StartsWith("Fireplace")))
                {
                    source.Stop();
                    source.enabled = false;
                }
            }
        }

        private void CreatePostProcessing()
        {
            var volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.72f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.9f, 0.8f));
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.32f);
            vignette.smoothness.Override(0.45f);
            grade = profile.Add<ColorAdjustments>(true);
            grade.contrast.Override(14f);
            grade.saturation.Override(8f);
            grade.postExposure.Override(0.15f);
            var lift = profile.Add<LiftGammaGain>(true);
            lift.lift.Override(new Vector4(0.98f, 0.98f, 1.05f, -0.02f));
            lift.gain.Override(new Vector4(1.04f, 1f, 0.96f, 0f));
            volume.sharedProfile = profile;
        }
    }
}
