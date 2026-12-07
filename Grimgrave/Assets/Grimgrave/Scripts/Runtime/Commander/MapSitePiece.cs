using System;
using Grimgrave.Core;
using Grimgrave.Towers;
using Grimgrave.UI;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.Commander
{
    /// <summary>
    /// A building site as a board-game piece on the war map. Point and pull the trigger to open its orders;
    /// squeeze the grip on a built tower to pick it up and move it.
    /// </summary>
    public sealed class MapSitePiece : MonoBehaviour, IPointerTarget
    {
        public const float PieceScale = 0.75f;
        /// <summary>
        /// With physical pieces the map pieces grow a little, so each is at least as wide as the real 1-inch
        /// piece standing on it (ruins already are; most towers were narrower).
        /// </summary>
        public const float PhysicalScaleBoost = 1.2f;
        private static float BodyScale => PieceScale * (GameSettings.PhysicalPieces ? PhysicalScaleBoost : 1f);
        private bool wasPhysical;

        private GameObject body;
        private GameObject ghost;
        private GameObject hoverRing;
        private GameObject selectedRing;
        private GameObject problemRing;
        private Vector3? physicalPosition;
        private bool physicalProblem;
        private WorldBar healthBar;
        private WorldBar progressBar;
        private int hoverCount;

        public TowerSite Site { get; private set; }
        public bool IsSelected { get; set; }
        public event Action<MapSitePiece> Clicked;

        public static MapSitePiece Create(Transform mapContent, TowerSite site)
        {
            var go = VisualFactory.CreateEmpty($"Piece {site.Index + 1}", mapContent, Layers.Commander);
            var piece = go.AddComponent<MapSitePiece>();
            piece.Site = site;
            piece.Build();
            return piece;
        }

        private void Build()
        {
            var collider = gameObject.AddComponent<CapsuleCollider>();
            collider.radius = 2.6f;
            collider.height = 9f;
            collider.center = Vector3.up * 3f;
            collider.isTrigger = true;
            gameObject.layer = Layers.Interactable;

            hoverRing = VisualFactory.CreateMesh("Hover", ModelLibrary.UnitRing(), transform, VisualFactory.Additive(Palette.UIAccent), Layers.Commander);
            hoverRing.transform.localPosition = Vector3.up * 0.15f;
            hoverRing.transform.localScale = Vector3.one * 2.8f;
            selectedRing = VisualFactory.CreateMesh("Selected", ModelLibrary.UnitRing(), transform, VisualFactory.Additive(Palette.Holy), Layers.Commander);
            selectedRing.transform.localPosition = Vector3.up * 0.2f;
            selectedRing.transform.localScale = Vector3.one * 3.2f;
            problemRing = VisualFactory.CreateMesh("Problem", ModelLibrary.UnitRing(), transform, VisualFactory.Additive(Palette.Invalid), Layers.Commander);
            problemRing.transform.localPosition = Vector3.up * 0.25f;
            problemRing.SetActive(false);

            healthBar = WorldBar.Create(transform, Vector3.up * 11f, 4f, 0.5f, new Color(0.75f, 0.12f, 0.1f), Layers.Commander);
            progressBar = WorldBar.Create(transform, Vector3.up * 9.5f, 4f, 0.5f, Palette.Holy, Layers.Commander);

            Site.Changed += _ => Rebuild();
            wasPhysical = GameSettings.PhysicalPieces;
            GameSettings.Changed += HandleSettingsChanged;
            Rebuild();
        }

        private void HandleSettingsChanged()
        {
            if (wasPhysical == GameSettings.PhysicalPieces) return;
            wasPhysical = GameSettings.PhysicalPieces;
            Rebuild();
        }

        private void OnDestroy() => GameSettings.Changed -= HandleSettingsChanged;

        public void Rebuild()
        {
            if (body != null) Destroy(body);
            if (ghost != null) Destroy(ghost);
            ghost = null;

            transform.localPosition = physicalPosition ?? Site.Position;
            transform.localRotation = Site.transform.rotation;

            Mesh mesh = Site.IsBuilt ? ModelLibrary.Tower(Site.Definition.type, Site.Upgrade).Body : ModelLibrary.Ruin(Site.RuinVariant);
            var tint = physicalProblem ? VisualFactory.Opaque(Palette.Invalid) : null;
            body = VisualFactory.CreateMesh("Body", mesh, transform, tint, Layers.Commander);
            body.transform.localScale = Vector3.one * BodyScale;
            AddTurret(body.transform);

            if (Site.State == SiteState.Ordered || (Site.IsBuilt && Site.PendingUpgrade != UpgradePath.None))
            {
                var pending = Site.State == SiteState.Ordered
                    ? ModelLibrary.Tower(Site.PendingDefinition.type, UpgradePath.None)
                    : ModelLibrary.Tower(Site.Definition.type, Site.PendingUpgrade);
                ghost = VisualFactory.CreateMesh("Order", pending.Body, transform, Effects.GhostMaterial, Layers.Commander);
                ghost.transform.localScale = Vector3.one * BodyScale * 1.03f;
            }
        }

        private void AddTurret(Transform parent)
        {
            if (!Site.IsBuilt) return;
            var model = ModelLibrary.Tower(Site.Definition.type, Site.Upgrade);
            if (model.Turret == null) return;
            var turret = VisualFactory.CreateMesh("Turret", model.Turret, parent, null, Layers.Commander);
            turret.transform.localPosition = model.TurretPivot;
        }

        /// <summary>
        /// Physical pieces: draws this piece where the real one stands instead of at its tower, red when the
        /// tower can't work there (it is switched off until the piece is moved somewhere valid). Null puts it back.
        /// </summary>
        public void ShowPhysical(Vector3? position, bool problem)
        {
            if (physicalPosition == position && physicalProblem == problem) return;
            bool rebuild = physicalProblem != problem;
            physicalPosition = position;
            physicalProblem = problem;
            transform.localPosition = position ?? Site.Position;
            problemRing.SetActive(problem);
            if (rebuild) Rebuild();
        }

        /// <summary>Hides the piece's own body while the commander carries a stand-in in their hand.</summary>
        public void SetCarried(bool carried)
        {
            body.SetActive(!carried);
            healthBar.SetVisible(false);
            progressBar.SetVisible(false);
        }

        private void LateUpdate()
        {
            hoverRing.SetActive(hoverCount > 0 && !IsSelected);
            selectedRing.SetActive(IsSelected);
            if (physicalPosition.HasValue) transform.localPosition = physicalPosition.Value;
            if (problemRing.activeSelf)
                problemRing.transform.localScale = Vector3.one * (3f + Mathf.Sin(Time.time * 6f) * 0.25f);
            if (Site.IsHeld) return;

            bool damaged = Site.IsBuilt && Site.Health.Fraction < 0.999f;
            healthBar.SetVisible(damaged);
            if (damaged) healthBar.SetFraction(Site.Health.Fraction);

            bool startingUp = Site.IsBuilt && Site.StartupRemaining > 0f;
            bool working = Site.AwaitsTrooper || startingUp;
            progressBar.SetVisible(working);
            if (working)
                progressBar.SetFraction(startingUp ? 1f - Site.StartupRemaining / Game.Balance.moveStartupTime : Site.Progress);

            if (ghost != null) ghost.transform.localScale = Vector3.one * BodyScale * (1.03f + Mathf.Sin(Time.time * 4f) * 0.02f);
        }

        public void OnPointerEnter(UIPointer pointer) => hoverCount++;
        public void OnPointerExit(UIPointer pointer) => hoverCount = Mathf.Max(0, hoverCount - 1);
        public void OnPointerDown(UIPointer pointer, Vector3 point) => Clicked?.Invoke(this);
        public void OnPointerDrag(UIPointer pointer, Vector3 point) { }
        public void OnPointerUp(UIPointer pointer) { }
    }
}
