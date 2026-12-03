using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;

namespace Grimgrave.Trailer
{
    /// <summary>
    /// Records one shot: every frame of a camera is piped to FFmpeg as raw video, then the shot's sound mix
    /// (from <see cref="AudioTracker"/>) is written alongside. Produces &lt;name&gt;.mp4 (with sound) and &lt;name&gt;.wav.
    /// </summary>
    public sealed class FrameRecorder
    {
        public const string FfmpegPath =
            @"C:\Users\charl\AppData\Local\Microsoft\WinGet\Packages\Gyan.FFmpeg_Microsoft.Winget.Source_8wekyb3d8bbwe\ffmpeg-8.0.1-full_build\bin\ffmpeg.exe";

        private readonly string folder;
        private readonly string name;
        private readonly int width;
        private readonly int height;
        private readonly int fps;
        private readonly RenderTexture target;
        private readonly Texture2D readback;
        private readonly byte[] frame;
        private readonly Process ffmpeg;
        private readonly Stream pipe;
        private readonly List<float> audio = new List<float>();

        public RenderTexture Target => target;
        public int FrameCount { get; private set; }
        public int AudioSamples => audio.Count;

        public FrameRecorder(string folder, string name, int width, int height, int fps)
        {
            this.folder = folder;
            this.name = name;
            this.width = width;
            this.height = height;
            this.fps = fps;
            Directory.CreateDirectory(folder);

            target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8, name = name };
            readback = new Texture2D(width, height, TextureFormat.RGB24, false);
            frame = new byte[width * height * 3];

            ffmpeg = Process.Start(new ProcessStartInfo
            {
                FileName = File.Exists(FfmpegPath) ? FfmpegPath : "ffmpeg",
                Arguments = $"-y -loglevel error -f rawvideo -pix_fmt rgb24 -s {width}x{height} -r {fps} -i - " +
                            $"-vf vflip -c:v libx264 -preset medium -crf 15 -pix_fmt yuv420p \"{VideoOnlyPath}\"",
                UseShellExecute = false,
                RedirectStandardInput = true,
                CreateNoWindow = true
            });
            pipe = ffmpeg.StandardInput.BaseStream;
        }

        private string VideoOnlyPath => Path.Combine(folder, name + "_video.mp4");
        private string WavPath => Path.Combine(folder, name + ".wav");
        private string FinalPath => Path.Combine(folder, name + ".mp4");

        /// <summary>Call once per rendered frame, at the end of the frame.</summary>
        public void Capture()
        {
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            RenderTexture.active = previous;
            readback.GetRawTextureData<byte>().CopyTo(frame);
            pipe.Write(frame, 0, frame.Length);
            FrameCount++;
        }

        /// <summary>Supplies the shot's mixed stereo sound track before <see cref="Finish"/>.</summary>
        public void SetAudio(float[] stereo)
        {
            audio.Clear();
            audio.AddRange(stereo);
        }

        /// <summary>Closes the video, writes the audio and muxes them together.</summary>
        public void Finish()
        {
            pipe.Flush();
            pipe.Close();
            ffmpeg.WaitForExit();

            if (audio.Count == 0)
            {
                // No sound was captured: keep the picture rather than muxing it down to nothing.
                if (File.Exists(FinalPath)) File.Delete(FinalPath);
                File.Move(VideoOnlyPath, FinalPath);
            }
            else
            {
                WriteWav(WavPath, audio, 2, AudioTracker.SampleRate);
                var mux = Process.Start(new ProcessStartInfo
                {
                    FileName = File.Exists(FfmpegPath) ? FfmpegPath : "ffmpeg",
                    Arguments = $"-y -loglevel error -i \"{VideoOnlyPath}\" -i \"{WavPath}\" -map 0:v -map 1:a -c:v copy -c:a aac -b:a 256k \"{FinalPath}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
                mux.WaitForExit();
                if (mux.ExitCode == 0 && new FileInfo(FinalPath).Length > 1024) File.Delete(VideoOnlyPath);
            }

            UnityEngine.Object.Destroy(readback);
            target.Release();
            UnityEngine.Object.Destroy(target);
        }

        private static void WriteWav(string path, List<float> samples, int channels, int sampleRate)
        {
            using var writer = new BinaryWriter(File.Create(path));
            int dataBytes = samples.Count * 2;
            writer.Write("RIFF".ToCharArray());
            writer.Write(36 + dataBytes);
            writer.Write("WAVEfmt ".ToCharArray());
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)channels);
            writer.Write(sampleRate);
            writer.Write(sampleRate * channels * 2);
            writer.Write((short)(channels * 2));
            writer.Write((short)16);
            writer.Write("data".ToCharArray());
            writer.Write(dataBytes);
            foreach (float sample in samples)
                writer.Write((short)(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue));
        }
    }
}
