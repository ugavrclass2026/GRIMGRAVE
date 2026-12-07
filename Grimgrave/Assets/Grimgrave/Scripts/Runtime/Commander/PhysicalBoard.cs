using System;
using System.Collections.Generic;
using System.IO;
using Grimgrave.Core;
using Grimgrave.Net;
using Grimgrave.Towers;
using Grimgrave.UI;
using Grimgrave.Visuals;
using Grimgrave.World;
using TMPro;
using UnityEngine;

namespace Grimgrave.Commander
{
    /// <summary>
    /// Real pieces on the real table. A webcam on the laptop (TableTracker/table_tracker.py) finds the ten red
    /// pieces and sends their positions; each piece is one building site.
    ///
    /// Setup: the match waits until ten pieces stand on the board, clear of the chapel and of each other, and
    /// have been still for a moment. The ruins then appear where the pieces are and the match begins.
    ///
    /// Play: any piece can be moved. Set down somewhere valid (and left still briefly), its building moves
    /// there. Somewhere invalid, the building turns red on the map and switches off, staying where the real
    /// piece is until that is moved somewhere valid. Standing a piece on the upgrade platform to the right of
    /// the map opens its build or upgrade menu (and switches it off until it goes back on the map).
    /// Lifting a piece or covering it with a hand changes nothing.
    ///
    /// The tracker works in board centimetres, which are battlefield metres on the 1:100 map, so its numbers
    /// are field coordinates as they arrive.
    /// </summary>
    public sealed class PhysicalBoard : MonoBehaviour
    {
        /// <summary>Centre of the upgrade platform: 36 cm right of the map's centre, level with it, on the real table.</summary>
        public static readonly Vector3 PlatformCenter = new Vector3(36f, 0f, 0f);
        public const float PlatformRadius = 6f;
        public const int PieceCount = 10;

        /// <summary>How far a moving piece may travel between two camera updates and still count as the same piece.</summary>
        private const float TrackRadius = 3f;
        /// <summary>
        /// A piece that has been standing still only keeps a detection this close (board cm). Wider, and a
        /// piece carried past it while it's hidden under a hand could be taken for it, swapping two towers.
        /// </summary>
        private const float StillTrackRadius = 1.5f;
        /// <summary>A piece further than this from its building has been moved.</summary>
        private const float MoveThreshold = 2f;
        /// <summary>A piece wobbling less than this is standing still.</summary>
        private const float StillRadius = 0.8f;
        /// <summary>How long a moved piece must stand still before its building follows.</summary>
        private const float SettleTime = 0.6f;
        /// <summary>How long all ten pieces must stand still before setup finishes.</summary>
        private const float SetupStillTime = 1.5f;
        /// <summary>No camera data for this long means the tracker isn't running.</summary>
        private const float SignalTimeout = 2f;
        private const float SitesInterval = 0.5f;

        private enum PieceStatus : byte
        {
            NoPiece = 0,
            InPlace = 1,
            Settling = 2,
            Blocked = 3,
            OnPlatform = 4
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
        }

        private MapView map;
        private Track[] tracks;
        private readonly List<Vector3> detections = new List<Vector3>();
        private readonly List<Transform> detectionRings = new List<Transform>();
        private TextMeshPro label;
        private TextMeshPro setupLabel;
        private GameObject platform;
        private GameObject platformGlow;
        private float lastData = -100f;
        private float sitesTimer;
        private float labelTimer;
        private byte[] pendingData;

        // Setup
        private readonly List<Vector3> setupPieces = new List<Vector3>();
        private readonly List<Vector3> lastSetupPieces = new List<Vector3>();
        private float setupStillSince;
        private string setupProblem;
        private bool setupDone;

        /// <summary>Waiting for the ten pieces before the match starts.</summary>
        public bool InSetup { get; private set; }
        /// <summary>Nothing left to set up before the start: physical pieces are off, or the ruins are placed.</summary>
        public bool BoardReady => !Active || setupDone;
        /// <summary>The site whose piece stands on the upgrade platform, or null.</summary>
        public TowerSite PlatformSite { get; private set; }
        /// <summary>Raised when a piece arrives on or leaves the upgrade platform (null when it's empty).</summary>
        public event Action<TowerSite> PlatformSiteChanged;

        /// <summary>Show a ring under every piece the camera sees (while lining the map up with the board).</summary>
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
            board.setupLabel = UIFactory.Text(table.Top, "", 0.032f, Palette.UIAccent, new Vector3(0f, 0.16f, 0.05f),
                0.8f, TextAlignmentOptions.Center, Layers.Commander);
            board.setupLabel.transform.localRotation = Quaternion.Euler(35f, 0f, 0f);
            board.Build();
            return board;
        }

        private void Build()
        {
            tracks = new Track[Game.Towers.Sites.Count];
            for (int i = 0; i < tracks.Length; i++) tracks[i] = new Track();

            platform = VisualFactory.CreateMesh("Upgrade Platform", ModelLibrary.UnitDisc(), map.Content, VisualFactory.Opaque(Palette.WoodDark * 1.3f), Layers.Commander);
            platform.transform.localPosition = PlatformCenter + Vector3.up * 0.1f;
            platform.transform.localScale = Vector3.one * PlatformRadius;
            platformGlow = VisualFactory.CreateMesh("Glow", ModelLibrary.UnitRing(), platform.transform, VisualFactory.Additive(Palette.Holy), Layers.Commander);
            platformGlow.transform.localPosition = Vector3.up * 0.02f;
            var platformText = UIFactory.Text(platform.transform, "UPGRADE", 0.22f, Palette.UIAccent, new Vector3(0f, 0.03f, -1.25f), 2f,
                TextAlignmentOptions.Center, Layers.Commander);
            platformText.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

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
            platform.SetActive(Active);
            if (!Active)
            {
                // Turned off mid-setup: start with the ruins where they already are.
                if (InSetup) FinishSetup(CurrentSitePositions());
                ReleaseAll();
            }
        }

        // ---- Setup ------------------------------------------------------------------------------

        /// <summary>
        /// Before the start, with physical pieces on: wait for all ten pieces, then stand the ruins on them.
        /// Switched on after the start, the pieces simply go on the buildings where they already are.
        /// </summary>
        public void BeginSetupIfActive()
        {
            if (!Active || InSetup || setupDone || !Game.IsRunning || Game.Manager.HasStarted) return;
            InSetup = true;
            setupStillSince = Time.unscaledTime;
            foreach (var piece in map.SitePieces) piece.gameObject.SetActive(false);
        }

        private void UpdateSetup()
        {
            setupPieces.Clear();
            foreach (var p in detections)
                if (Mathf.Abs(p.x) <= FieldLayout.HalfSize && Mathf.Abs(p.z) <= FieldLayout.HalfSize) setupPieces.Add(p);

            bool still = setupPieces.Count == lastSetupPieces.Count;
            for (int i = 0; still && i < setupPieces.Count; i++)
            {
                float nearest = float.MaxValue;
                foreach (var q in lastSetupPieces) nearest = Mathf.Min(nearest, Flat(setupPieces[i], q));
                still = nearest < StillRadius;
            }
            lastSetupPieces.Clear();
            lastSetupPieces.AddRange(setupPieces);

            setupProblem = null;
            bool ready = setupPieces.Count == PieceCount && Game.Towers.ValidateRuinLayout(setupPieces, out setupProblem);
            if (ready && !GameSettings.BoardPose.HasValue)
            {
                // The ruins go where the pieces are, so the map has to be lined up with the board first.
                ready = false;
                setupProblem = "Line the map up with the board first:\nSettings > Align map to board";
            }
            if (!ready || !still) setupStillSince = Time.unscaledTime;
            if (ready && Time.unscaledTime - setupStillSince >= SetupStillTime) FinishSetup(setupPieces);
        }

        private void FinishSetup(IReadOnlyList<Vector3> positions)
        {
            var ruins = new List<Vector3>(positions);
            InSetup = false;
            setupDone = true;
            setupLabel.text = "";
            if (NetSession.IsReplica)
            {
                NetSession.Send(NetCommands.Board(ruins));
                NetCommands.ApplyBoard(ruins); // show it straight away; the host's snapshots will agree
            }
            else
            {
                NetCommands.ApplyBoard(ruins);
            }

            float now = Time.unscaledTime;
            for (int i = 0; i < tracks.Length && i < ruins.Count; i++)
            {
                var track = tracks[i];
                track.HasPiece = Active;
                track.Visible = Active;
                track.Piece = ruins[i];
                track.SettleAnchor = ruins[i];
                track.SettleStart = now;
                track.Status = Active ? PieceStatus.InPlace : PieceStatus.NoPiece;
            }
            foreach (var piece in map.SitePieces) piece.gameObject.SetActive(true);
        }

        private List<Vector3> CurrentSitePositions()
        {
            var positions = new List<Vector3>();
            foreach (var site in Game.Towers.Sites) positions.Add(site.Position);
            return positions;
        }

        // ---- Camera data ------------------------------------------------------------------------

        // Messages arrive from VelNet's update; handle them in ours.
        private void Receive(byte[] data) => pendingData = data;

        private void Update()
        {
            BeginSetupIfActive();
            if (pendingData != null)
            {
                var data = pendingData;
                pendingData = null;
                try
                {
                    Parse(data);
                    if (Active && Game.IsRunning)
                    {
                        if (InSetup) UpdateSetup();
                        else Match();
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Grimgrave] Bad table tracker message: {e.Message}");
                }
            }

            if (!Active) return;
            UpdateRings();
            platformGlow.SetActive(PlatformSite != null);

            sitesTimer -= Time.unscaledDeltaTime;
            if (sitesTimer <= 0f)
            {
                sitesTimer = SitesInterval;
                SendSites();
            }

            labelTimer -= Time.unscaledDeltaTime;
            if (labelTimer <= 0f)
            {
                labelTimer = 0.2f;
                label.text = Describe();
                setupLabel.text = InSetup ? DescribeSetup() : "";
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

        // ---- Which piece is which building ------------------------------------------------------

        private readonly List<(float distance, int track, int detection)> pairs = new List<(float, int, int)>();
        private readonly HashSet<int> usedTracks = new HashSet<int>();
        private readonly HashSet<int> usedDetections = new HashSet<int>();

        private void Match()
        {
            var sites = Game.Towers.Sites;
            usedTracks.Clear();
            usedDetections.Clear();

            float now = Time.unscaledTime;

            // 1. Pieces seen last time that are still (nearly) where they were. One that has been standing
            //    still must be found right where it stands; a moving one may have travelled a little further.
            pairs.Clear();
            for (int t = 0; t < tracks.Length; t++)
            {
                var track = tracks[t];
                if (!track.HasPiece || !track.Visible) continue;
                bool still = now - track.SettleStart >= SettleTime;
                float radius = still ? StillTrackRadius : TrackRadius;
                for (int d = 0; d < detections.Count; d++)
                {
                    float distance = Flat(track.Piece, detections[d]);
                    if (distance < radius) pairs.Add((distance, t, d));
                }
            }
            AssignClosest();

            // 2. Pieces uncovered (a hand moved away, or lifted and put straight back): a missing piece seen
            //    again right where it was is the same piece, before anything else can claim that spot.
            pairs.Clear();
            for (int t = 0; t < tracks.Length; t++)
            {
                if (usedTracks.Contains(t) || !tracks[t].HasPiece) continue;
                for (int d = 0; d < detections.Count; d++)
                {
                    if (usedDetections.Contains(d)) continue;
                    float distance = Flat(tracks[t].Piece, detections[d]);
                    if (distance < StillTrackRadius) pairs.Add((distance, t, d));
                }
            }
            AssignClosest();

            // 3. Pieces set down somewhere new after being lifted: each goes to the building whose piece went
            //    missing closest to it. A piece never seen yet is expected at its building.
            pairs.Clear();
            for (int t = 0; t < tracks.Length; t++)
            {
                if (usedTracks.Contains(t)) continue;
                Vector3 anchor = tracks[t].HasPiece ? tracks[t].Piece : sites[t].Position;
                for (int d = 0; d < detections.Count; d++)
                    if (!usedDetections.Contains(d)) pairs.Add((Flat(anchor, detections[d]), t, d));
            }
            AssignClosest();

            for (int t = 0; t < tracks.Length; t++)
            {
                if (!usedTracks.Contains(t)) tracks[t].Visible = false;
                UpdateTrack(t, tracks[t], sites[t]);
            }
        }

        private void AssignClosest()
        {
            pairs.Sort((a, b) => a.distance.CompareTo(b.distance));
            foreach (var (_, t, d) in pairs)
            {
                if (usedTracks.Contains(t) || usedDetections.Contains(d)) continue;
                usedTracks.Add(t);
                usedDetections.Add(d);
                var track = tracks[t];
                track.Piece = detections[d];
                track.HasPiece = true;
                track.Visible = true;
            }
        }

        // ---- Moving buildings -------------------------------------------------------------------

        private void UpdateTrack(int index, Track track, TowerSite site)
        {
            var mapPiece = map.SitePieces[index];
            if (!track.HasPiece)
            {
                track.Status = PieceStatus.NoPiece;
                return;
            }
            if (!track.Visible) return; // lifted or covered: nothing changes until it's seen again

            float now = Time.unscaledTime;
            if (Flat(track.Piece, track.SettleAnchor) > StillRadius)
            {
                track.SettleAnchor = track.Piece;
                track.SettleStart = now;
            }

            // On the upgrade platform: the building switches off and its menu opens.
            if (Flat(track.Piece, PlatformCenter) < PlatformRadius)
            {
                track.Status = PieceStatus.OnPlatform;
                track.Problem = null;
                if (!site.IsHeld) site.BeginMove();
                mapPiece.ShowPhysical(track.Piece, false);
                if (PlatformSite == null) SetPlatformSite(site);
                return;
            }
            if (PlatformSite == site) SetPlatformSite(null);

            bool atSite = Flat(track.Piece, site.Position) < MoveThreshold;
            if (atSite && !site.IsHeld)
            {
                track.Status = PieceStatus.InPlace;
                track.Problem = null;
                mapPiece.ShowPhysical(null, false);
                return;
            }

            if (now - track.SettleStart < SettleTime)
            {
                // Still moving: the map piece follows the real one.
                if (track.Status != PieceStatus.Blocked) track.Status = PieceStatus.Settling;
                mapPiece.ShowPhysical(track.Piece, track.Status == PieceStatus.Blocked);
                return;
            }

            if (Game.Towers.ValidatePlacement(site, track.Piece, out string reason))
            {
                if (!site.IsHeld) site.BeginMove();
                site.EndMove(track.Piece);
                track.Status = PieceStatus.InPlace;
                track.Problem = null;
                mapPiece.ShowPhysical(null, false);
                return;
            }

            // Somewhere it can't go: switched off, shown red where the real piece is.
            if (!site.IsHeld) site.BeginMove();
            track.Status = PieceStatus.Blocked;
            track.Problem = reason;
            mapPiece.ShowPhysical(track.Piece, true);
        }

        private void SetPlatformSite(TowerSite site)
        {
            if (PlatformSite == site) return;
            PlatformSite = site;
            PlatformSiteChanged?.Invoke(site);
        }

        /// <summary>Physical pieces turned off: every building goes back to working where it stands.</summary>
        private void ReleaseAll()
        {
            if (tracks == null) return;
            var sites = Game.Towers.Sites;
            for (int i = 0; i < tracks.Length; i++)
            {
                tracks[i].HasPiece = false;
                tracks[i].Status = PieceStatus.NoPiece;
                map.SitePieces[i].ShowPhysical(null, false);
                if (sites[i].IsHeld) sites[i].EndMove(sites[i].Position);
            }
            SetPlatformSite(null);
            foreach (var ring in detectionRings) ring.gameObject.SetActive(false);
        }

        private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        // ---- Showing it -------------------------------------------------------------------------

        private void UpdateRings()
        {
            // Every piece the camera sees: while lining the map up, and during setup (no ruins yet).
            int shown = (ShowDetections || InSetup) && HasSignal ? detections.Count : 0;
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

        /// <summary>One line on the board's state before the start, for the start screens.</summary>
        public string SetupStatus => !Active ? "Physical pieces off" : setupDone ? "Board set up" : DescribeSetup().Replace("\n", " ");

        private string DescribeSetup()
        {
            if (!HasSignal) return "Waiting for the table camera...";
            int count = setupPieces.Count;
            if (count < PieceCount) return $"Stand all {PieceCount} pieces on the board\n{count} / {PieceCount}";
            if (count > PieceCount) return $"Only {PieceCount} pieces on the board, please\n{count} / {PieceCount}";
            if (setupProblem != null) return setupProblem;
            return "Hold still...";
        }

        private string Describe()
        {
            if (!HasSignal)
                return NetSession.Instance != null && NetSession.Instance.CurrentStatus == NetSession.Status.Failed
                    ? "Table camera: can't reach the server"
                    : "Table camera: no signal. Start the tracker on the laptop.";
            if (!GameSettings.BoardPose.HasValue) return $"Table camera: {detections.Count} pieces. Map not lined up: Settings > Align map to board";
            if (InSetup) return $"Table camera: {detections.Count} pieces";
            foreach (var track in tracks)
                if (track.Status == PieceStatus.Blocked && track.Problem != null) return "A piece can't go there: " + track.Problem;
            return $"Table camera: {detections.Count} pieces";
        }

        /// <summary>Tells the tracker where every building is and how its piece is doing, for its preview.</summary>
        private void SendSites()
        {
            if (NetSession.Instance == null) return;
            var sites = Game.Towers.Sites;
            using var stream = new MemoryStream(5 + sites.Count * 9);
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
            writer.Write((byte)(InSetup ? 1 : 0));
            NetSession.Send(stream.ToArray());
        }
    }
}
