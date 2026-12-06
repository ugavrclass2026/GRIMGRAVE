using System.Collections.Generic;
using System.IO;
using Grimgrave.Core;
using Grimgrave.Net;
using Grimgrave.Towers;
using Grimgrave.UI;
using Grimgrave.Visuals;
using TMPro;
using UnityEngine;

namespace Grimgrave.Commander
{
    /// <summary>
    /// Real pieces on the real table. A webcam on the laptop (TableTracker/table_tracker.py) finds the red pieces
    /// and sends their positions; each piece belongs to one tower. Lifting a piece or covering it with a hand
    /// does nothing; setting it down somewhere new and leaving it still for a moment moves that tower there,
    /// exactly like carrying the virtual piece.
    ///
    /// The tracker works in board centimetres, which are battlefield metres on the 1:100 map, so its numbers
    /// are field coordinates as they arrive.
    /// </summary>
    public sealed class PhysicalBoard : MonoBehaviour
    {
        /// <summary>How far a piece may travel between two camera updates and still count as the same piece.</summary>
        private const float TrackRadius = 3f;
        /// <summary>A piece further than this from its tower has been moved.</summary>
        private const float MoveThreshold = 2f;
        /// <summary>A piece wobbling less than this is standing still.</summary>
        private const float StillRadius = 0.8f;
        /// <summary>How long a moved piece must stand still before its tower follows.</summary>
        private const float SettleTime = 0.6f;
        /// <summary>No camera data for this long means the tracker isn't running.</summary>
        private const float SignalTimeout = 2f;
        private const float SitesInterval = 0.5f;

        private enum PieceStatus : byte
        {
            NoPiece = 0,
            InPlace = 1,
            Settling = 2,
            Blocked = 3
        }

        private sealed class Track
        {
            public bool HasPiece;
            public bool Visible;
            public Vector3 Piece;
            public Vector3 SettleAnchor;
            public float SettleStart;
            public PieceStatus Status;
            public string Problem;
            public Transform Ring;
            public MeshRenderer RingRenderer;
        }

        private MapView map;
        private Track[] tracks;
        private readonly List<Vector3> detections = new List<Vector3>();
        private readonly List<Transform> detectionRings = new List<Transform>();
        private TextMeshPro label;
        private float lastData = -100f;
        private float sitesTimer;
        private float labelTimer;
        private byte[] pendingData;

        /// <summary>Show a ring under every piece the camera sees (used while lining the map up with the board).</summary>
        public bool ShowDetections { get; set; }
        public bool Active => GameSettings.PhysicalPieces;
        public bool HasSignal => Time.unscaledTime - lastData < SignalTimeout;
        public IReadOnlyList<Vector3> Detections => detections;

        public static PhysicalBoard Create(WarTable table)
        {
            var board = table.gameObject.AddComponent<PhysicalBoard>();
            board.map = table.Map;
            board.label = UIFactory.Text(table.Top, "", 0.018f, Palette.UITextDim, new Vector3(0f, 0.002f, -WarTable.Depth * 0.5f + 0.05f),
                0.9f, TextAlignmentOptions.Center, Layers.Commander);
            board.label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            board.Build();
            return board;
        }

        private void Build()
        {
            var sites = Game.Towers.Sites;
            tracks = new Track[sites.Count];
            for (int i = 0; i < tracks.Length; i++)
            {
                var ring = VisualFactory.CreateMesh("Physical Piece", ModelLibrary.UnitRing(), map.Content, VisualFactory.Additive(Palette.Invalid), Layers.Commander);
                ring.SetActive(false);
                tracks[i] = new Track { Ring = ring.transform, RingRenderer = ring.GetComponent<MeshRenderer>() };
            }
            NetSession.TrackerDataReceived += Receive;
            GameSettings.Changed += HandleSettingsChanged;
            HandleSettingsChanged();
        }

        private void OnDestroy()
        {
            NetSession.TrackerDataReceived -= Receive;
            GameSettings.Changed -= HandleSettingsChanged;
        }

        private void HandleSettingsChanged()
        {
            // An offline game has no connection of its own; open one just to hear the tracker.
            if (Active && NetSession.Instance == null) NetSession.GoOnline(trackingOnly: true);
            label.gameObject.SetActive(Active);
            if (!Active) HideRings();
        }

        // ---- Camera data ------------------------------------------------------------------------

        // Messages arrive from VelNet's update; handle them in ours, after the game has moved this frame.
        private void Receive(byte[] data) => pendingData = data;

        private void Update()
        {
            if (pendingData != null)
            {
                var data = pendingData;
                pendingData = null;
                try
                {
                    Parse(data);
                    if (Active && Game.IsRunning) Match();
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning($"[Grimgrave] Bad table tracker message: {e.Message}");
                }
            }

            if (!Active) return;
            UpdateRings();

            sitesTimer -= Time.unscaledDeltaTime;
            if (sitesTimer <= 0f)
            {
                sitesTimer = SitesInterval;
                SendSites();
            }

            labelTimer -= Time.unscaledDeltaTime;
            if (labelTimer <= 0f)
            {
                labelTimer = 0.25f;
                label.text = Describe();
            }
        }

        private void Parse(byte[] data)
        {
            using var reader = new BinaryReader(new MemoryStream(data, 1, data.Length - 1));
            reader.ReadByte(); // format version
            var size = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            if (size != GameSettings.BoardSize) GameSettings.BoardSize = size;
            int count = reader.ReadByte();
            detections.Clear();
            for (int i = 0; i < count; i++)
            {
                float x = reader.ReadSingle(), z = reader.ReadSingle();
                detections.Add(new Vector3(x, 0f, z));
            }
            lastData = Time.unscaledTime;
        }

        // ---- Which piece is which tower ---------------------------------------------------------

        private readonly List<(float distance, int track, int detection)> pairs = new List<(float, int, int)>();
        private readonly HashSet<int> usedTracks = new HashSet<int>();
        private readonly HashSet<int> usedDetections = new HashSet<int>();

        private void Match()
        {
            var sites = Game.Towers.Sites;
            usedTracks.Clear();
            usedDetections.Clear();

            // 1. Pieces seen last time that are still (nearly) where they were.
            pairs.Clear();
            for (int t = 0; t < tracks.Length; t++)
            {
                if (!tracks[t].HasPiece || !tracks[t].Visible) continue;
                for (int d = 0; d < detections.Count; d++)
                {
                    float distance = Flat(tracks[t].Piece, detections[d]);
                    if (distance < TrackRadius) pairs.Add((distance, t, d));
                }
            }
            AssignClosest(pairs, assign: true);

            // 2. Pieces that reappeared (put down after being lifted or uncovered): give each to the tower whose
            //    piece went missing closest to it. Before a piece has ever been seen, its tower's spot is used.
            pairs.Clear();
            for (int t = 0; t < tracks.Length; t++)
            {
                if (usedTracks.Contains(t)) continue;
                Vector3 anchor = tracks[t].HasPiece ? tracks[t].Piece : sites[t].Position;
                for (int d = 0; d < detections.Count; d++)
                    if (!usedDetections.Contains(d)) pairs.Add((Flat(anchor, detections[d]), t, d));
            }
            AssignClosest(pairs, assign: true);

            for (int t = 0; t < tracks.Length; t++)
            {
                if (!usedTracks.Contains(t)) tracks[t].Visible = false;
                UpdateTrack(tracks[t], sites[t]);
            }
        }

        private void AssignClosest(List<(float distance, int track, int detection)> candidates, bool assign)
        {
            candidates.Sort((a, b) => a.distance.CompareTo(b.distance));
            foreach (var (_, t, d) in candidates)
            {
                if (usedTracks.Contains(t) || usedDetections.Contains(d)) continue;
                usedTracks.Add(t);
                usedDetections.Add(d);
                if (!assign) continue;
                var track = tracks[t];
                track.Piece = detections[d];
                track.HasPiece = true;
                track.Visible = true;
            }
        }

        // ---- Moving towers ----------------------------------------------------------------------

        private void UpdateTrack(Track track, TowerSite site)
        {
            if (!track.HasPiece)
            {
                track.Status = PieceStatus.NoPiece;
                return;
            }
            if (!track.Visible) return; // lifted or covered: keep the last state until it's seen again

            float now = Time.unscaledTime;
            if (Flat(track.Piece, track.SettleAnchor) > StillRadius)
            {
                track.SettleAnchor = track.Piece;
                track.SettleStart = now;
            }

            if (Flat(track.Piece, site.Position) < MoveThreshold)
            {
                track.Status = PieceStatus.InPlace;
                track.Problem = null;
                return;
            }

            if (now - track.SettleStart < SettleTime || site.IsHeld)
            {
                track.Status = PieceStatus.Settling;
                return;
            }

            if (!site.CanMove)
            {
                track.Status = PieceStatus.Blocked;
                track.Problem = "Only built towers can move. Put the piece back on its spot.";
                return;
            }
            if (!Game.Towers.ValidatePlacement(site, track.Piece, out string reason))
            {
                track.Status = PieceStatus.Blocked;
                track.Problem = reason;
                return;
            }

            site.BeginMove();
            site.EndMove(track.Piece);
            track.Status = PieceStatus.InPlace;
            track.Problem = null;
        }

        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        // ---- Showing it -------------------------------------------------------------------------

        private void UpdateRings()
        {
            var sites = Game.Towers.Sites;
            for (int t = 0; t < tracks.Length; t++)
            {
                var track = tracks[t];
                bool show = track.HasPiece && (track.Status == PieceStatus.Settling || track.Status == PieceStatus.Blocked);
                track.Ring.gameObject.SetActive(show);
                if (!show) continue;
                track.Ring.localPosition = new Vector3(track.Piece.x, 0.25f, track.Piece.z);
                float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.08f;
                track.Ring.localScale = Vector3.one * sites[t].FootprintRadius * 1.2f * pulse;
                track.RingRenderer.sharedMaterial = VisualFactory.Additive(track.Status == PieceStatus.Blocked ? Palette.Invalid : Palette.Valid);
            }

            int shown = ShowDetections && HasSignal ? detections.Count : 0;
            while (detectionRings.Count < shown)
            {
                var ring = VisualFactory.CreateMesh("Seen Piece", ModelLibrary.UnitRing(), map.Content, VisualFactory.Additive(Palette.Holy), Layers.Commander);
                detectionRings.Add(ring.transform);
            }
            for (int i = 0; i < detectionRings.Count; i++)
            {
                bool visible = i < shown;
                detectionRings[i].gameObject.SetActive(visible);
                if (!visible) continue;
                detectionRings[i].localPosition = new Vector3(detections[i].x, 0.3f, detections[i].z);
                detectionRings[i].localScale = Vector3.one * 1.27f; // the real piece's radius
            }
        }

        private void HideRings()
        {
            if (tracks != null) foreach (var track in tracks) track.Ring.gameObject.SetActive(false);
            foreach (var ring in detectionRings) ring.gameObject.SetActive(false);
        }

        private string Describe()
        {
            if (!HasSignal)
                return NetSession.Instance != null && NetSession.Instance.CurrentStatus == NetSession.Status.Failed
                    ? "Table camera: can't reach the server"
                    : "Table camera: no signal. Start the tracker on the laptop.";
            if (!GameSettings.BoardPose.HasValue) return $"Table camera: {detections.Count} pieces. Map not lined up: Settings > Align map to board";
            foreach (var track in tracks)
                if (track.Status == PieceStatus.Blocked && track.Problem != null) return track.Problem;
            return $"Table camera: {detections.Count} pieces";
        }

        /// <summary>Tells the tracker where every tower is and whether its piece is on it, for its preview.</summary>
        private void SendSites()
        {
            if (NetSession.Instance == null) return;
            var sites = Game.Towers.Sites;
            using var stream = new MemoryStream(4 + sites.Count * 9);
            using var writer = new BinaryWriter(stream);
            writer.Write(NetSession.MsgSites);
            writer.Write((byte)sites.Count);
            for (int i = 0; i < sites.Count; i++)
            {
                Vector3 p = sites[i].Position;
                writer.Write(p.x);
                writer.Write(p.z);
                writer.Write((byte)tracks[i].Status);
            }
            NetSession.Send(stream.ToArray());
        }
    }
}
