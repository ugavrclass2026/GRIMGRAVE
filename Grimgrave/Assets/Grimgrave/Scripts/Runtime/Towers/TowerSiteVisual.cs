using Grimgrave.Core;
using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.Towers
{
    /// <summary>
    /// What the trooper sees at a building site: rubble, a ghostly blueprint and beacon while the commander's
    /// order waits for them, the finished tower with an aiming turret, and health or progress bars. The bars
    /// hang just above head height on the side facing the viewer, and a faint ring on the ground shows how close
    /// the keeper must stand to build or repair.
    /// </summary>
    public sealed class TowerSiteVisual : MonoBehaviour
    {
        private TowerSite site;
        private GameObject ruin;
        private GameObject body;
        private Transform turret;
        private GameObject ghost;
        private GameObject beacon;
        private WorldBar healthBar;
        private WorldBar progressBar;
        private GameObject workRing;
        private MeshRenderer workRingRenderer;
        private bool workRingLit;
        private ParticleSystem smoke;
        private TowerModel model;
        private TowerBehaviour subscribedBehaviour;
        private Quaternion turretGoal = Quaternion.identity;
        private float recoil;

        public bool HasMuzzle => turret != null && site.IsBuilt;
        public Vector3 MuzzlePosition => HasMuzzle ? turret.TransformPoint(model.Muzzle) : transform.position + Vector3.up * 2f;

        public void Initialize(TowerSite owner)
        {
            site = owner;
            site.Changed += _ => Rebuild();
            healthBar = WorldBar.Create(transform, Vector3.up * BarHeight, BarWidth, 0.09f, new Color(0.75f, 0.12f, 0.1f), Layers.Field);
            progressBar = WorldBar.Create(transform, Vector3.up * BarHeight, BarWidth, 0.09f, Palette.Holy, Layers.Field);
            workRing = VisualFactory.CreateMesh("Work Range", ModelLibrary.ThinRing(), transform, VisualFactory.Additive(WorkRingDim), Layers.Field);
            workRing.transform.localPosition = Vector3.up * 0.05f;
            workRingRenderer = workRing.GetComponent<MeshRenderer>();
            workRing.SetActive(false);
            smoke = Effects.CreateAttached(EffectKind.SmokeColumn, transform, Vector3.up * 2f);
            Rebuild();
        }

        private void Rebuild()
        {
            DestroyChild(ref ruin);
            DestroyChild(ref body);
            DestroyChild(ref ghost);
            DestroyChild(ref beacon);
            turret = null;

            if (subscribedBehaviour != null) subscribedBehaviour.Fired -= HandleFired;
            subscribedBehaviour = null;

            if (site.IsHeld) return;

            if (!site.IsBuilt)
            {
                ruin = VisualFactory.CreateMesh("Ruin", ModelLibrary.Ruin(site.RuinVariant), transform, null, Layers.Field);
            }
            else
            {
                model = ModelLibrary.Tower(site.Definition.type, site.Upgrade);
                body = VisualFactory.CreateMesh("Tower", model.Body, transform, null, Layers.Field);
                if (model.Turret != null)
                {
                    var turretObject = VisualFactory.CreateMesh("Turret", model.Turret, body.transform, null, Layers.Field);
                    turretObject.transform.localPosition = model.TurretPivot;
                    turret = turretObject.transform;
                }
                subscribedBehaviour = site.Behaviour;
                subscribedBehaviour.Fired += HandleFired;
                AddStandingFires();
            }

            TowerDefinition pending = site.State == SiteState.Ordered ? site.PendingDefinition : null;
            if (pending != null || (site.IsBuilt && site.PendingUpgrade != UpgradePath.None))
            {
                var ghostModel = pending != null
                    ? ModelLibrary.Tower(pending.type, UpgradePath.None)
                    : ModelLibrary.Tower(site.Definition.type, site.PendingUpgrade);
                ghost = VisualFactory.CreateMesh("Blueprint", ghostModel.Body, transform, Effects.GhostMaterial, Layers.Field);
                ghost.transform.localScale = Vector3.one * 1.02f;
                beacon = VisualFactory.CreateMesh("Beacon", ModelLibrary.Beacon(), transform, Effects.BeaconMaterial(Palette.Holy), Layers.Field);
                beacon.transform.localScale = new Vector3(1.4f, 40f, 1.4f);
            }
        }

        /// <summary>Pilot flames that burn while the tower stands: the scorcher's maw and the fire-arrow brazier.</summary>
        private void AddStandingFires()
        {
            if (site.Definition.type == TowerType.Scorcher && turret != null)
                Effects.CreateFire(turret, model.Muzzle + new Vector3(0f, -0.05f, -0.1f), 0.28f, Layers.Field, smoke: false, autoPlay: true);
            else if (site.Definition.type == TowerType.ArcherOutpost && site.Upgrade == UpgradePath.A)
                Effects.CreateFire(body.transform, new Vector3(0.75f, 4.45f, 0.75f), 0.35f, Layers.Field, smoke: true, autoPlay: true);
        }

        private void DestroyChild(ref GameObject child)
        {
            if (child != null) Destroy(child);
            child = null;
        }

        private const float BarHeight = 2.2f;
        private const float BarWidth = 1.2f;
        private static readonly Color WorkRingDim = Palette.Holy * 0.22f;
        private static readonly Color WorkRingLit = Palette.Holy * 0.5f;

        /// <summary>Hangs the bars on the tower's face toward the viewer, just above head height.</summary>
        private void PlaceBars(bool showHealth, bool showProgress)
        {
            if (!showHealth && !showProgress) return;
            var camera = Camera.main;
            Vector3 toViewer = camera != null ? camera.transform.position - transform.position : -transform.forward;
            toViewer.y = 0f;
            toViewer = toViewer.sqrMagnitude > 0.001f ? toViewer.normalized : Vector3.forward;
            Vector3 anchor = transform.position + toViewer * (site.FootprintRadius + 0.3f) + Vector3.up * BarHeight;
            progressBar.transform.position = anchor;
            healthBar.transform.position = anchor + Vector3.up * (showProgress ? 0.17f : 0f);
        }

        /// <summary>The ring the keeper stands inside to build or repair, lit while they're working here.</summary>
        private void UpdateWorkRing()
        {
            bool needsWork = !site.IsHeld && (site.AwaitsTrooper || site.NeedsRepair);
            if (workRing.activeSelf != needsWork) workRing.SetActive(needsWork);
            if (!needsWork) return;
            workRing.transform.localScale = Vector3.one * (site.FootprintRadius + Game.Balance.constructionRadius);
            bool lit = Game.Towers.CurrentWorkSite == site;
            if (lit == workRingLit) return;
            workRingLit = lit;
            workRingRenderer.sharedMaterial = VisualFactory.Additive(lit ? WorkRingLit : WorkRingDim);
        }

        private void HandleFired(Vector3 target)
        {
            if (turret == null) return;
            Vector3 direction = turret.parent.InverseTransformDirection(target - turret.position);
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.001f) turretGoal = Quaternion.LookRotation(direction);
            recoil = 1f;
        }

        private void LateUpdate()
        {
            if (site == null) return;

            if (turret != null)
            {
                turret.localRotation = Quaternion.Slerp(turret.localRotation, turretGoal, Time.deltaTime * 8f);
                recoil = Mathf.MoveTowards(recoil, 0f, Time.deltaTime * 4f);
                turret.localPosition = model.TurretPivot + turret.localRotation * Vector3.back * (recoil * 0.12f);
            }

            bool showHealth = site.IsBuilt && !site.IsHeld && site.Health.Fraction < 0.999f;
            healthBar.SetVisible(showHealth);
            if (showHealth) healthBar.SetFraction(site.Health.Fraction);

            bool startingUp = site.IsBuilt && !site.IsHeld && site.StartupRemaining > 0f;
            bool showProgress = (site.AwaitsTrooper && !site.IsHeld) || startingUp;
            progressBar.SetVisible(showProgress);
            if (showProgress)
                progressBar.SetFraction(startingUp ? 1f - site.StartupRemaining / Game.Balance.moveStartupTime : site.Progress);

            PlaceBars(showHealth, showProgress);
            UpdateWorkRing();

            bool burning = site.IsBuilt && !site.IsHeld && site.Health.Fraction < 0.45f;
            if (burning && !smoke.isEmitting) smoke.Play();
            else if (!burning && smoke.isEmitting) smoke.Stop();

            if (ghost != null)
                ghost.transform.localScale = Vector3.one * (1.02f + Mathf.Sin(Time.time * 3f) * 0.01f);
        }
    }
}
