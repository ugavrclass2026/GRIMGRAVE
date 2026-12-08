using System.Text;
using Grimgrave.Core;
using Grimgrave.UI;
using Grimgrave.Visuals;
using TMPro;
using UnityEngine;

namespace Grimgrave.Commander
{
    /// <summary>
    /// The commander's table. Its top always sits at the calibrated height of the player's real table, and it
    /// can be recentred in front of them. It carries the map and two brass-framed ledgers.
    /// </summary>
    public sealed class WarTable : MonoBehaviour
    {
        public const float Width = 1.7f;
        public const float Depth = 1.15f;
        private const float TopThickness = 0.05f;
        /// <summary>Gap between the player's head and the near edge after recentring.</summary>
        private const float NearEdgeDistance = 0.32f;

        [SerializeField] private Transform top;
        [SerializeField] private Transform legs;
        [SerializeField] private TextMeshPro intel;
        [SerializeField] private TextMeshPro status;
        private readonly StringBuilder builder = new StringBuilder();
        private float refreshTimer;
        private bool initialized;

        /// <summary>The table-top surface; children sit exactly on the real table.</summary>
        public Transform Top => top;
        public MapView Map { get; private set; }

        /// <summary>
        /// Builds the table's furniture: slab, legs, candles and the two ledger boards. Used when baking the
        /// Game scene, so the result can be edited by hand.
        /// </summary>
        public static WarTable Build(Transform parent)
        {
            var go = VisualFactory.CreateEmpty("War Table", parent, Layers.Commander);
            var table = go.AddComponent<WarTable>();
            table.BuildFurniture();
            return table;
        }

        private void BuildFurniture()
        {
            top = VisualFactory.CreateEmpty("Top", transform, Layers.Commander).transform;
            var slab = new MeshBuilder();
            slab.Box(new Vector3(0, -TopThickness * 0.5f, 0), new Vector3(Width, TopThickness, Depth), Palette.WoodDark);
            slab.Box(new Vector3(0, -TopThickness - 0.04f, 0), new Vector3(Width - 0.1f, 0.08f, Depth - 0.1f), Palette.WoodDark * 0.8f);
            slab.Box(new Vector3(0, 0.0005f, 0), new Vector3(Width - 0.06f, 0.001f, Depth - 0.06f), Palette.Velvet * 0.8f);
            // Candles and a pile of coins at the corners.
            foreach (var corner in new[] { new Vector3(-0.72f, 0, 0.45f), new Vector3(0.72f, 0, 0.45f) })
            {
                slab.Cylinder(corner, 0.05f, 0.04f, 0.02f, 8, Palette.Gold, 0.2f);
                slab.Cylinder(corner + Vector3.up * 0.02f, 0.022f, 0.02f, 0.16f, 8, Palette.Bone);
            }
            for (int i = 0; i < 9; i++)
                slab.Cylinder(new Vector3(-0.68f + (i % 3) * 0.035f, i / 3 * 0.006f, -0.42f + (i % 2) * 0.02f), 0.016f, 0.016f, 0.005f, 8, Palette.Gold, 0.5f);
            VisualFactory.CreateMesh("Slab", slab.Build("War Table Top"), top, null, Layers.Commander);

            foreach (var corner in new[] { new Vector3(-0.72f, 0, 0.45f), new Vector3(0.72f, 0, 0.45f) })
                Effects.CreateCandleFlame(top, corner + Vector3.up * 0.2f, Layers.Commander);
            var candleLight = new GameObject("Candle Light") { layer = Layers.Commander }.AddComponent<Light>();
            candleLight.transform.SetParent(top, false);
            candleLight.transform.localPosition = new Vector3(0f, 0.45f, 0.1f);
            candleLight.type = LightType.Point;
            candleLight.color = Palette.Candle;
            candleLight.range = 1.6f;
            candleLight.intensity = 0.55f;
            candleLight.gameObject.AddComponent<World.LightFlicker>();

            legs = VisualFactory.CreateEmpty("Legs", transform, Layers.Commander).transform;
            var legMesh = new MeshBuilder();
            foreach (var corner in new[] { new Vector3(-0.75f, 0, -0.48f), new Vector3(0.75f, 0, -0.48f), new Vector3(-0.75f, 0, 0.48f), new Vector3(0.75f, 0, 0.48f) })
                legMesh.Cylinder(corner, 0.05f, 0.06f, 1f, 6, Palette.WoodDark);
            VisualFactory.CreateMesh("Legs", legMesh.Build("Table Legs"), legs, null, Layers.Commander);

            intel = Ledger(new Vector3(-0.66f, 0.0f, -0.05f), "INCOMING");
            status = Ledger(new Vector3(0.66f, 0.0f, -0.05f), "THE CHAPEL");
            ApplyHeight();
        }

        /// <summary>Brings the table to life for a match: the live war map and the calibrated height.</summary>
        public void Initialize()
        {
            if (initialized) return;
            initialized = true;
            Map = MapView.Create(top);
            // The ledgers are baked into the scene: make their text shrink to fit here, at runtime.
            UIFactory.FitInto(intel, intel.rectTransform.sizeDelta);
            UIFactory.FitInto(status, status.rectTransform.sizeDelta);
            ApplyHeight();
            GameSettings.Changed += ApplyHeight;
        }

        /// <summary>
        /// Adds a button at the foot of the left ledger ("INCOMING"). Physical-piece play has no controllers,
        /// so the settings are opened by tapping this with a finger.
        /// </summary>
        public UI.UIButton AddLedgerButton(string label, System.Action onClick)
        {
            Transform board = intel.transform.parent;
            // Keep the text's top edge where it was and leave room for the button under it.
            intel.rectTransform.sizeDelta = new Vector2(0.27f, 0.17f);
            intel.transform.localPosition = new Vector3(0f, 0.005f, 0f);
            return UI.UIFactory.Button(board, label, new Vector2(0.16f, 0.045f), new Vector3(0f, -0.115f, -0.008f), onClick);
        }

        private TextMeshPro Ledger(Vector3 position, string title)
        {
            var board = VisualFactory.CreateEmpty(title, top, Layers.UI).transform;
            board.localPosition = position + new Vector3(0, 0.11f, 0);
            board.localRotation = Quaternion.Euler(55f, 0f, 0f);
            var plate = VisualFactory.CreateMesh("Parchment", ModelLibrary.UnitCube(), board, VisualFactory.Opaque(Palette.Parchment * 0.85f), Layers.UI);
            plate.transform.localScale = new Vector3(0.3f, 0.3f, 0.006f);
            var frame = VisualFactory.CreateMesh("Frame", ModelLibrary.UnitCube(), board, VisualFactory.Opaque(Palette.UIPanelEdge), Layers.UI);
            frame.transform.localScale = new Vector3(0.315f, 0.315f, 0.004f);
            frame.transform.localPosition = new Vector3(0, 0, 0.004f);
            var stand = VisualFactory.CreateMesh("Stand", ModelLibrary.UnitCube(), top, VisualFactory.Opaque(Palette.WoodDark), Layers.Commander);
            stand.transform.localPosition = position + new Vector3(0, 0.05f, 0.08f);
            stand.transform.localScale = new Vector3(0.03f, 0.1f, 0.03f);
            UIFactory.Text(board, title, 0.024f, new Color(0.35f, 0.08f, 0.06f), new Vector3(0, 0.12f, 0), 0.28f, TextAlignmentOptions.Center, Layers.UI);
            var text = UIFactory.Text(board, "", 0.016f, new Color(0.15f, 0.1f, 0.07f), new Vector3(0, -0.02f, 0), 0.27f, TextAlignmentOptions.TopLeft, Layers.UI);
            UIFactory.FitInto(text, new Vector2(0.27f, 0.22f)); // long status (e.g. the hands-only controls) shrinks to fit
            return text;
        }

        private void ApplyHeight()
        {
            float height = GameSettings.TableHeight;
            top.localPosition = Vector3.up * height;
            legs.localScale = new Vector3(1f, height - TopThickness - 0.08f, 1f);
        }

        /// <summary>Places the table squarely in front of the player, near edge just beyond their lap.</summary>
        public void Recenter(Transform head, Vector3 floor)
        {
            Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 headFloor = new Vector3(head.position.x, floor.y, head.position.z);
            transform.position = headFloor + forward * (NearEdgeDistance + Depth * 0.5f);
            transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }

        private void Update()
        {
            refreshTimer -= Time.unscaledDeltaTime;
            if (!initialized || refreshTimer > 0f || Game.Manager == null) return;
            refreshTimer = 0.25f;
            intel.text = IntelText();
            status.text = StatusText();
        }

        private string IntelText()
        {
            var waves = Game.Waves;
            var plan = waves.CurrentPlan;
            builder.Clear();
            if (plan == null) return "";
            // Nothing is known of the first wave until the match starts.
            if (!Game.Manager.HasStarted) return "<b>The night has not begun</b>\nScouts report once the game starts.";
            builder.Append(waves.IsSpawning ? $"<b>Wave {plan.Number}</b> is emerging\n" : $"<b>Wave {plan.Number}</b> in {Mathf.CeilToInt(waves.TimeUntilNextWave)}s\n");
            builder.Append($"From {plan.SpawnPoints.Count} {(plan.SpawnPoints.Count == 1 ? "place" : "places")}:\n");
            var totals = new System.Collections.Generic.Dictionary<string, int>();
            foreach (var group in plan.Groups)
            {
                totals.TryGetValue(group.Enemy.displayName, out int count);
                totals[group.Enemy.displayName] = count + group.Count;
            }
            foreach (var pair in totals) builder.Append($"  {pair.Value} x {pair.Key}\n");
            builder.Append($"\nFoes on the field: {Game.Enemies.AliveCount}");
            if (Game.Events.Active.Count > 0)
            {
                builder.Append("\n\n<b>Omens</b>");
                foreach (var fieldEvent in Game.Events.Active) builder.Append($"\n  {fieldEvent.Title}");
            }
            return builder.ToString();
        }

        private string StatusText()
        {
            var core = Game.Towers.Core;
            var trooper = Game.Trooper;
            builder.Clear();
            builder.Append($"Treasury: <b>{Game.Economy.Gold}</b> gold (+{Game.Economy.IncomePerSecond:0.#}/s)\n");
            builder.Append($"Chapel: {Mathf.CeilToInt(core.Health.Current)} / {Mathf.CeilToInt(core.Health.Max)}\n");
            if (trooper.IsDead) builder.Append($"Keeper: <color=#8A1010>fallen</color>, rises in {Mathf.CeilToInt(trooper.RespawnRemaining)}s\n");
            else builder.Append($"Keeper: {Mathf.CeilToInt(trooper.Health.Current)} health, {Game.Database.Get(trooper.Arsenal.Active).displayName}\n");
            builder.Append($"Waves held: {Game.Manager.WavesSurvived}   Slain: {Game.Manager.Kills}\n\n");
            builder.Append(GameSettings.PhysicalPieces
                ? "<size=85%>Move a real piece: moves its tower\nPiece on the gold platform: its orders\nFingertip on a button: press it\nHold a fingertip on the map: ping\nSettings: the button on the left</size>"
                : "<size=85%>Trigger: orders, or ping the map\nGrip: lift and move a tower\nMenu button: settings</size>");
            return builder.ToString();
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= ApplyHeight;
        }
    }
}
