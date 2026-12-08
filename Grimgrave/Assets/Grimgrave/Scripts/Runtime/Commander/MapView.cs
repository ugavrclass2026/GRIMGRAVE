using System.Collections.Generic;
using System.Linq;
using System.Text;
using Grimgrave.Core;
using Grimgrave.Enemies;
using Grimgrave.FieldEvents;
using Grimgrave.Towers;
using Grimgrave.UI;
using Grimgrave.Visuals;
using Grimgrave.Waves;
using Grimgrave.World;
using TMPro;
using UnityEngine;

namespace Grimgrave.Commander
{
    /// <summary>
    /// The living war map on the commander's table. Every object on the field has a miniature here at
    /// 1:100 scale: towers, enemies, the trooper, events, incoming waves and pings.
    /// </summary>
    public sealed class MapView : MonoBehaviour
    {
        public const float Scale = 0.01f;
        public const float Extent = 45f;
        private const float EnemyMarkerScale = 1.7f;
        private const float LabelHeight = 0.014f;

        private Transform content;
        private Transform labels;
        private MapSurface surface;
        private Transform trooperMarker;
        private Transform trooperRing;
        private TextMeshPro darknessNotice;

        private readonly Dictionary<Enemy, Transform> enemyMarkers = new Dictionary<Enemy, Transform>();
        private readonly Dictionary<FieldEvent, (Transform marker, TextMeshPro label)> eventMarkers = new Dictionary<FieldEvent, (Transform, TextMeshPro)>();
        private readonly List<(Transform banner, TextMeshPro label, int index)> waveMarkers = new List<(Transform, TextMeshPro, int)>();
        private readonly Dictionary<PingSystem.Ping, Transform> pingMarkers = new Dictionary<PingSystem.Ping, Transform>();
        private readonly List<GameObject> wallPieces = new List<GameObject>();
        private Transform rangeRing;
        private Transform rangeDisc;
        private MeshRenderer rangeRingRenderer;
        private MeshRenderer rangeDiscRenderer;
        private bool rangeValid = true;

        // Hits: an enemy marker flashes and swells when it takes damage, and towers' shots streak across the map.
        private const float HitFlashTime = 0.22f;
        private const float TracerTime = 0.16f;
        private readonly Dictionary<Enemy, float> lastHit = new Dictionary<Enemy, float>();
        private readonly Dictionary<Enemy, GameObject> hitSparks = new Dictionary<Enemy, GameObject>();
        private readonly Dictionary<TowerSite, TowerBehaviour> shotSources = new Dictionary<TowerSite, TowerBehaviour>();
        private readonly Dictionary<TowerSite, System.Action<Vector3>> shotHandlers = new Dictionary<TowerSite, System.Action<Vector3>>();
        private readonly List<(LineRenderer line, float until)> tracers = new List<(LineRenderer, float)>();

        public Transform Content => content;
        public MapSurface Surface => surface;
        public List<MapSitePiece> SitePieces { get; } = new List<MapSitePiece>();

        public Vector3 FieldToWorld(Vector3 field) => content.TransformPoint(field);
        public Vector3 WorldToField(Vector3 world) => FieldLayout.Flatten(content.InverseTransformPoint(world));
        public Vector3 Up => content.up;

        public static MapView Create(Transform tableTop)
        {
            var go = VisualFactory.CreateEmpty("War Map", tableTop, Layers.Commander);
            var map = go.AddComponent<MapView>();
            map.Build();
            return map;
        }

        private void Build()
        {
            float size = Extent * 2f * Scale;
            var parchment = new Material(VisualFactory.Assets.litPlain) { name = "Parchment" };
            parchment.SetTexture("_BaseMap", ParchmentTexture.Generate(Extent));
            parchment.SetColor("_BaseColor", new Color(0.62f, 0.6f, 0.58f));
            var sheet = VisualFactory.CreateMesh("Parchment", MapSheet(size), transform, parchment, Layers.Commander);
            sheet.transform.localPosition = Vector3.up * 0.002f;

            var frame = new MeshBuilder();
            float half = size * 0.5f + 0.015f;
            frame.Box(new Vector3(0, 0.006f, half), new Vector3(size + 0.06f, 0.012f, 0.03f), Palette.WoodDark);
            frame.Box(new Vector3(0, 0.006f, -half), new Vector3(size + 0.06f, 0.012f, 0.03f), Palette.WoodDark);
            frame.Box(new Vector3(half, 0.006f, 0), new Vector3(0.03f, 0.012f, size), Palette.WoodDark);
            frame.Box(new Vector3(-half, 0.006f, 0), new Vector3(0.03f, 0.012f, size), Palette.WoodDark);
            VisualFactory.CreateMesh("Frame", frame.Build("Map Frame"), transform, null, Layers.Commander);

            var surfaceObject = VisualFactory.CreateEmpty("Surface", transform, Layers.Interactable);
            var box = surfaceObject.AddComponent<BoxCollider>();
            box.size = new Vector3(FieldLayout.HalfSize * 2f * Scale, 0.004f, FieldLayout.HalfSize * 2f * Scale);
            box.center = Vector3.up * 0.003f;
            box.isTrigger = true;
            surface = surfaceObject.AddComponent<MapSurface>();

            content = VisualFactory.CreateEmpty("Miniatures", transform, Layers.Commander).transform;
            content.localPosition = Vector3.up * 0.004f;
            content.localScale = Vector3.one * Scale;
            labels = VisualFactory.CreateEmpty("Labels", transform, Layers.Commander).transform;

            var core = VisualFactory.CreateMesh("Chapel", ModelLibrary.CentralTower(), content, null, Layers.Commander);
            core.transform.localScale = Vector3.one * MapSitePiece.PieceScale;

            foreach (var site in Game.Towers.Sites)
                SitePieces.Add(MapSitePiece.Create(content, site));

            trooperMarker = VisualFactory.CreateMesh("Trooper", ModelLibrary.TrooperPawn(), content, null, Layers.Commander).transform;
            trooperMarker.localScale = Vector3.one * 1.3f;
            trooperRing = VisualFactory.CreateMesh("Trooper Ring", ModelLibrary.UnitRing(), content, VisualFactory.Additive(Palette.Holy), Layers.Commander).transform;

            var ring = VisualFactory.CreateMesh("Range", ModelLibrary.UnitRing(), content, null, Layers.Commander);
            rangeRing = ring.transform;
            rangeRingRenderer = ring.GetComponent<MeshRenderer>();
            rangeRing.gameObject.SetActive(false);
            var disc = VisualFactory.CreateMesh("Range Fill", ModelLibrary.UnitDisc(), content, null, Layers.Commander);
            rangeDisc = disc.transform;
            rangeDiscRenderer = disc.GetComponent<MeshRenderer>();
            rangeDisc.gameObject.SetActive(false);
            TintRange(true);

            darknessNotice = UIFactory.Text(labels, "A moonstone idol clouds your sight.\nEnemies are hidden.", 0.02f, Palette.Moonstone,
                Vector3.up * 0.12f, 0.5f, TextAlignmentOptions.Center, Layers.Commander);
            darknessNotice.gameObject.SetActive(false);

            Game.Enemies.Spawned += AddEnemy;
            Game.Enemies.Died += RemoveEnemy;
            Game.Events.EventStarted += AddEvent;
            Game.Events.EventEnded += RemoveEvent;
            Game.Waves.WaveAnnounced += ShowWave;
            Game.Waves.WaveStarted += ShowWave;
            Game.Waves.WaveFinishedSpawning += _ => ClearWaveMarkers();
            Game.Pings.Pinged += AddPing;
            Game.Towers.Walls.Rebuilt += RebuildWalls;

            if (Game.Waves.CurrentPlan != null) ShowWave(Game.Waves.CurrentPlan);
        }

        private static Mesh MapSheet(float size)
        {
            float h = size * 0.5f;
            var mesh = new Mesh { name = "Map Sheet" };
            mesh.vertices = new[] { new Vector3(-h, 0, -h), new Vector3(-h, 0, h), new Vector3(h, 0, h), new Vector3(h, 0, -h) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---- Per-frame mirroring ----------------------------------------------------------------

        private void LateUpdate()
        {
            bool hidden = Game.Events.IsDarknessActive;
            darknessNotice.gameObject.SetActive(hidden);
            foreach (var pair in enemyMarkers)
            {
                var marker = pair.Value;
                marker.gameObject.SetActive(!hidden);
                if (hidden) continue;
                marker.localPosition = pair.Key.transform.position;
                marker.localRotation = pair.Key.transform.rotation;
            }

            var trooper = Game.Trooper;
            bool alive = trooper != null && !trooper.IsDead;
            trooperMarker.gameObject.SetActive(alive);
            trooperRing.gameObject.SetActive(alive);
            if (alive)
            {
                trooperMarker.localPosition = trooper.Position;
                Vector3 facing = FieldLayout.Flatten(trooper.Body.HeadPosition - trooper.Position);
                trooperRing.localPosition = trooper.Position + Vector3.up * 0.1f;
                trooperRing.localScale = Vector3.one * (1.6f + Mathf.Sin(Time.time * 4f) * 0.3f);
                if (facing.sqrMagnitude > 0.0001f) trooperMarker.localRotation = Quaternion.LookRotation(facing);
            }

            foreach (var pair in eventMarkers)
            {
                var fieldEvent = pair.Key;
                if (fieldEvent == null) continue;
                pair.Value.marker.localPosition = fieldEvent.Position;
                pair.Value.label.text = EventLabel(fieldEvent);
                PlaceLabel(pair.Value.label.transform, fieldEvent.Position, 0.07f);
            }

            UpdateWaveLabels();
            UpdatePings();
            UpdateHits();
        }

        // ---- Enemies ----------------------------------------------------------------------------

        private void AddEnemy(Enemy enemy)
        {
            var marker = VisualFactory.CreateMesh(enemy.Definition.displayName, ModelLibrary.Enemy(enemy.Definition.type).Merged, content, null, Layers.Commander);
            marker.transform.localScale = Vector3.one * EnemyMarkerScale;
            marker.transform.localPosition = enemy.transform.position;
            enemyMarkers[enemy] = marker.transform;

            // A bright burst over the marker while it is being hit (a child, so it follows and scales with it).
            var spark = VisualFactory.CreateMesh("Hit", ModelLibrary.UnitSphere(), marker.transform,
                VisualFactory.Additive(new Color(0.8f, 0.35f, 0.22f)), Layers.Commander);
            spark.transform.localPosition = Vector3.up * (enemy.Definition.bodyHeight * 0.55f);
            spark.SetActive(false);
            hitSparks[enemy] = spark;
            enemy.Damaged += HandleEnemyDamaged;
        }

        private void RemoveEnemy(Enemy enemy)
        {
            enemy.Damaged -= HandleEnemyDamaged;
            lastHit.Remove(enemy);
            hitSparks.Remove(enemy);
            if (!enemyMarkers.TryGetValue(enemy, out var marker)) return;
            enemyMarkers.Remove(enemy);
            if (marker != null) Destroy(marker.gameObject);
        }

        private void HandleEnemyDamaged(Enemy enemy) => lastHit[enemy] = Time.time;

        // ---- Hits and tower shots ---------------------------------------------------------------

        private void UpdateHits()
        {
            float now = Time.time;
            foreach (var pair in enemyMarkers)
            {
                if (!hitSparks.TryGetValue(pair.Key, out var spark) || spark == null) continue;
                float since = lastHit.TryGetValue(pair.Key, out float at) ? now - at : float.MaxValue;
                bool flashing = since < HitFlashTime;
                if (spark.activeSelf != flashing) spark.SetActive(flashing);
                float flash = flashing ? 1f - since / HitFlashTime : 0f;
                pair.Value.localScale = Vector3.one * EnemyMarkerScale * (1f + 0.3f * flash);
                if (flashing) spark.transform.localScale = Vector3.one * (0.5f + 0.4f * flash);
            }

            // Towers rebuild their behaviour when built, upgraded or moved: follow whichever one is current.
            foreach (var site in Game.Towers.Sites)
            {
                var behaviour = site.IsBuilt ? site.Behaviour : null;
                shotSources.TryGetValue(site, out var current);
                if (behaviour == current) continue;
                if (current != null && shotHandlers.TryGetValue(site, out var old)) current.Fired -= old;
                shotSources[site] = behaviour;
                if (behaviour == null) continue;
                if (!shotHandlers.TryGetValue(site, out var handler))
                {
                    var owner = site;
                    handler = target => AddTracer(owner, target);
                    shotHandlers[site] = handler;
                }
                behaviour.Fired += handler;
            }

            for (int i = tracers.Count - 1; i >= 0; i--)
            {
                var (line, until) = tracers[i];
                float left = until - now;
                if (left > 0f)
                {
                    float alpha = Mathf.Clamp01(left / TracerTime);
                    line.widthMultiplier = 0.0022f * alpha;
                    continue;
                }
                line.gameObject.SetActive(false);
                tracers.RemoveAt(i);
                spareTracers.Push(line);
            }
        }

        private readonly Stack<LineRenderer> spareTracers = new Stack<LineRenderer>();

        /// <summary>A brief streak on the map from a tower's top to what it shot at.</summary>
        private void AddTracer(TowerSite site, Vector3 target)
        {
            if (Game.Events.IsDarknessActive || FieldLayout.FlatDistance(site.Position, target) < 1.5f) return;
            LineRenderer line = spareTracers.Count > 0 ? spareTracers.Pop() : NewTracer();
            line.gameObject.SetActive(true);
            line.SetPosition(0, FieldToWorld(site.Position + Vector3.up * 6f * MapSitePiece.PieceScale));
            line.SetPosition(1, FieldToWorld(new Vector3(target.x, Mathf.Max(0.5f, target.y), target.z)));
            line.widthMultiplier = 0.0022f;
            tracers.Add((line, Time.time + TracerTime));
        }

        private LineRenderer NewTracer()
        {
            var go = VisualFactory.CreateEmpty("Shot", transform, Layers.Commander);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1f));
            line.sharedMaterial = VisualFactory.Additive(new Color(1f, 0.82f, 0.45f));
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return line;
        }

        // ---- Events -----------------------------------------------------------------------------

        private void AddEvent(FieldEvent fieldEvent)
        {
            Mesh mesh;
            switch (fieldEvent.Kind)
            {
                case FieldEventKind.GoldChest: mesh = ModelLibrary.GoldChest(); break;
                case FieldEventKind.Tombstone: mesh = ModelLibrary.CursedTombstone(); break;
                case FieldEventKind.RatAttack: mesh = ModelLibrary.Rat(); break;
                default: mesh = ModelLibrary.MoonstoneIdol(); break;
            }
            var marker = VisualFactory.CreateEmpty(fieldEvent.Title, content, Layers.Commander).transform;
            var model = VisualFactory.CreateMesh("Model", mesh, marker, null, Layers.Commander);
            model.transform.localScale = Vector3.one * (fieldEvent.Kind == FieldEventKind.RatAttack ? 8f : 2f);
            if (fieldEvent.Kind == FieldEventKind.RatAttack) model.transform.localPosition = new Vector3(2.5f, 0f, 0f);
            var beacon = VisualFactory.CreateMesh("Beacon", ModelLibrary.Beacon(), marker, Effects.BeaconMaterial(EventColor(fieldEvent.Kind)), Layers.Commander);
            beacon.transform.localScale = new Vector3(2f, 14f, 2f);
            var label = UIFactory.Text(labels, "", LabelHeight, EventColor(fieldEvent.Kind), Vector3.zero, 0.3f, TextAlignmentOptions.Center, Layers.Commander);
            eventMarkers[fieldEvent] = (marker, label);
        }

        private void RemoveEvent(FieldEvent fieldEvent)
        {
            if (!eventMarkers.TryGetValue(fieldEvent, out var entry)) return;
            eventMarkers.Remove(fieldEvent);
            Destroy(entry.marker.gameObject);
            Destroy(entry.label.gameObject);
        }

        private static Color EventColor(FieldEventKind kind)
        {
            switch (kind)
            {
                case FieldEventKind.GoldChest: return Palette.Gold;
                case FieldEventKind.Tombstone: return Palette.Cursed;
                case FieldEventKind.RatAttack: return new Color(1f, 0.45f, 0.4f);
                default: return Palette.Moonstone;
            }
        }

        private static string EventLabel(FieldEvent fieldEvent)
        {
            string text = $"<b>{fieldEvent.Title}</b>\n<size=70%>{fieldEvent.Objective}</size>";
            if (fieldEvent.TimeRemaining.HasValue) text += $"\n<size=80%>{Mathf.CeilToInt(fieldEvent.TimeRemaining.Value)}s</size>";
            return text;
        }

        // ---- Waves ------------------------------------------------------------------------------

        private WavePlan shownPlan;

        private void ShowWave(WavePlan plan)
        {
            ClearWaveMarkers();
            shownPlan = plan;
            for (int i = 0; i < plan.SpawnPoints.Count; i++)
            {
                Vector3 point = FieldLayout.Clamp(plan.SpawnPoints[i], -1.5f);
                var banner = VisualFactory.CreateMesh("Wave Banner", ModelLibrary.WaveBanner(), content, null, Layers.Commander).transform;
                banner.localPosition = point;
                banner.localRotation = Quaternion.LookRotation(-FieldLayout.Flatten(point));
                var label = UIFactory.Text(labels, "", LabelHeight, new Color(1f, 0.55f, 0.45f), Vector3.zero, 0.3f, TextAlignmentOptions.Center, Layers.Commander);
                if (Game.Manager == null || !Game.Manager.HasStarted)
                {
                    banner.gameObject.SetActive(false);
                    label.gameObject.SetActive(false);
                }
                waveMarkers.Add((banner, label, i));
            }
        }

        private void ClearWaveMarkers()
        {
            foreach (var (banner, label, _) in waveMarkers)
            {
                if (banner != null) Destroy(banner.gameObject);
                if (label != null) Destroy(label.gameObject);
            }
            waveMarkers.Clear();
        }

        private readonly StringBuilder builder = new StringBuilder();

        private void UpdateWaveLabels()
        {
            if (shownPlan == null) return;
            var waves = Game.Waves;
            // The first wave's flags stay hidden until the match starts: setting up gives nothing away.
            bool show = Game.Manager != null && Game.Manager.HasStarted;
            foreach (var (banner, label, index) in waveMarkers)
            {
                if (banner == null || label == null) continue;
                if (banner.gameObject.activeSelf != show)
                {
                    banner.gameObject.SetActive(show);
                    label.gameObject.SetActive(show);
                }
                if (!show) continue;
                builder.Clear();
                builder.Append(waves.IsSpawning ? $"<b>Wave {shownPlan.Number}</b> emerging" : $"<b>Wave {shownPlan.Number}</b> in {Mathf.CeilToInt(waves.TimeUntilNextWave)}s");
                foreach (var (enemy, count) in shownPlan.CompositionAt(index))
                    builder.Append($"\n<size=75%>{count} x {enemy.displayName}</size>");
                label.text = builder.ToString();
                PlaceLabel(label.transform, banner.localPosition, 0.11f);
                float pulse = 1f + Mathf.Sin(Time.time * 5f) * 0.06f;
                banner.localScale = Vector3.one * pulse;
            }
        }

        // ---- Pings and walls --------------------------------------------------------------------

        private void AddPing(PingSystem.Ping ping)
        {
            var marker = VisualFactory.CreateEmpty("Ping", content, Layers.Commander).transform;
            marker.localPosition = ping.Position;
            var beacon = VisualFactory.CreateMesh("Beacon", ModelLibrary.Beacon(), marker, Effects.BeaconMaterial(Palette.Spectral), Layers.Commander);
            beacon.transform.localScale = new Vector3(1.6f, 18f, 1.6f);
            var ring = VisualFactory.CreateMesh("Ring", ModelLibrary.UnitRing(), marker, VisualFactory.Additive(Palette.Spectral), Layers.Commander);
            ring.transform.localScale = Vector3.one * 2.5f;
            pingMarkers[ping] = marker;
        }

        private void UpdatePings()
        {
            var expired = pingMarkers.Keys.Where(p => !Game.Pings.Active.Contains(p)).ToList();
            foreach (var ping in expired)
            {
                Destroy(pingMarkers[ping].gameObject);
                pingMarkers.Remove(ping);
            }
            foreach (var pair in pingMarkers)
                pair.Value.localScale = Vector3.one * (1f + Mathf.Sin(Time.time * 6f) * 0.15f);
        }

        private void RebuildWalls()
        {
            foreach (var piece in wallPieces) Destroy(piece);
            wallPieces.Clear();
            foreach (var segment in Game.Towers.Walls.Segments)
            {
                Vector3 a = segment.A.Position, b = segment.B.Position;
                float length = FieldLayout.FlatDistance(a, b);
                var wall = VisualFactory.CreateMesh("Wall", ModelLibrary.WallSegment(length, false), content, null, Layers.Commander);
                wall.transform.localPosition = a;
                wall.transform.localRotation = Quaternion.LookRotation(FieldLayout.Flatten(b - a));
                wall.transform.localScale = new Vector3(1f, MapSitePiece.PieceScale, length / Mathf.Max(0.5f, Mathf.Round(length * 4f) / 4f));
                wallPieces.Add(wall);
            }
        }

        // ---- Helpers ----------------------------------------------------------------------------

        /// <summary>
        /// Shows a tower's reach as a ring with a faint fill: while it is hovered, selected or carried. A carried
        /// tower shows it where it would land, red where it can't be set down.
        /// </summary>
        public void ShowRange(TowerSite site, Vector3? at = null, bool valid = true)
        {
            float range = RangeOf(site);
            bool show = range > 0f;
            if (rangeRing.gameObject.activeSelf != show)
            {
                rangeRing.gameObject.SetActive(show);
                rangeDisc.gameObject.SetActive(show);
            }
            if (!show) return;
            if (valid != rangeValid) TintRange(valid);
            Vector3 center = FieldLayout.Flatten(at ?? site.Position);
            rangeRing.localPosition = center + Vector3.up * 0.15f;
            rangeRing.localScale = Vector3.one * range;
            rangeDisc.localPosition = center + Vector3.up * 0.1f;
            rangeDisc.localScale = Vector3.one * range;
        }

        private static float RangeOf(TowerSite site)
        {
            if (site == null) return 0f;
            if (site.IsBuilt && site.Behaviour != null) return site.Behaviour.Range;
            if (site.State == SiteState.Ordered && site.PendingDefinition != null) return site.PendingDefinition.range;
            return 0f;
        }

        private void TintRange(bool valid)
        {
            rangeValid = valid;
            Color color = valid ? new Color(1f, 0.85f, 0.5f) : Palette.Invalid;
            rangeRingRenderer.sharedMaterial = VisualFactory.Additive(color * 0.75f);
            rangeDiscRenderer.sharedMaterial = VisualFactory.Additive(color * 0.09f);
        }

        private void PlaceLabel(Transform label, Vector3 fieldPosition, float height)
        {
            label.position = FieldToWorld(fieldPosition) + content.up * height;
            var camera = Camera.main;
            if (camera == null) return;
            Vector3 toLabel = label.position - camera.transform.position;
            if (toLabel.sqrMagnitude > 0.0001f) label.rotation = Quaternion.LookRotation(toLabel, Vector3.up);
        }

        public MapSitePiece PieceFor(TowerSite site) => SitePieces.FirstOrDefault(p => p.Site == site);
    }
}
