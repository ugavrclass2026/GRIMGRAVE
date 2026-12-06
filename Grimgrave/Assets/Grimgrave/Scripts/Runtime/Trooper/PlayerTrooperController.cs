using System.Collections.Generic;
using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Towers;
using Grimgrave.Trooper.Weapons;
using Grimgrave.UI;
using Grimgrave.Visuals;
using Grimgrave.World;
using Grimgrave.XR;
using TMPro;
using UnityEngine;

namespace Grimgrave.Trooper
{
    /// <summary>
    /// The local player as the trooper: owns the VR rig on the field, the held weapon, holster and racks,
    /// teleporting, snap turning, menus and all first-person feedback.
    /// </summary>
    public sealed class PlayerTrooperController : MonoBehaviour, ITrooperBody
    {
        private const float SnapTurnDegrees = 45f;
        private const float HolsterRadius = 0.25f;
        private const float ConstructionTickInterval = 0.45f;

        private XRRig rig;
        private TrooperUnit unit;
        private Weapon weapon;
        private WeaponType? equippedType;
        private TeleportController teleport;
        private ScreenOverlay overlay;
        private WristHud hud;
        private SettingsMenu settings;
        private StartScreen startScreen;
        private bool startScreenShown;
        private GameOverMenu gameOver;
        private UIPointer leftPointer;
        private UIPointer rightPointer;
        private TextMeshPro deathText;
        private GameObject holsterModel;
        private WeaponType? holsterModelType;
        private readonly List<WeaponRack> racks = new List<WeaponRack>();
        private readonly Dictionary<TowerSite, WeaponRack> barrackRacks = new Dictionary<TowerSite, WeaponRack>();
        private bool snapLatched;
        private bool leftHanded;
        private float constructionTick;

        public Vector3 FeetPosition => rig.FeetPosition;
        public Vector3 HeadPosition => rig.Head.position;

        private HandRig WeaponHand => GameSettings.LeftHanded ? rig.Left : rig.Right;
        private HandRig OffHand => GameSettings.LeftHanded ? rig.Right : rig.Left;

        public static PlayerTrooperController Create(TrooperUnit unit)
        {
            int mask = ~((1 << Layers.Commander) | (1 << Layers.Interactable));
            var spawn = FieldLayout.TrooperSpawn;
            var rig = XRRig.Create("Trooper Rig", spawn.position, spawn.rotation.eulerAngles.y, mask, false);
            var controller = rig.gameObject.AddComponent<PlayerTrooperController>();
            controller.Build(rig, unit);
            return controller;
        }

        private void Build(XRRig owner, TrooperUnit trooper)
        {
            rig = owner;
            unit = trooper;
            unit.Initialize(this);
            leftHanded = GameSettings.LeftHanded;

            overlay = ScreenOverlay.Create(rig.Head);
            teleport = gameObject.AddComponent<TeleportController>();
            teleport.Initialize(rig, unit, overlay);
            teleport.Hand = OffHand;
            hud = WristHud.Create(OffHand);

            leftPointer = UIPointer.Attach(rig.Left, 1 << Layers.UI);
            rightPointer = UIPointer.Attach(rig.Right, 1 << Layers.UI);
            SetPointersActive(false);

            settings = SettingsMenu.Create(rig, new SettingsMenu.Options { InGame = true, Role = PlayerRole.Trooper });
            settings.OpenChanged += open =>
            {
                SetPointersActive(open || startScreen != null);
                if (open) SuspendActions();
            };

            deathText = UIFactory.Text(rig.Head, "", 0.06f, new Color(0.85f, 0.2f, 0.18f), new Vector3(0, 0, 1.2f), 1.2f, TextAlignmentOptions.Center, 0);
            deathText.gameObject.SetActive(false);

            unit.Damaged += amount =>
            {
                overlay.Hurt(0.35f + amount / 40f);
                WeaponHand.Haptic(0.6f, 0.12f);
                OffHand.Haptic(0.6f, 0.12f);
            };
            unit.Arsenal.Changed += Equip;
            GameSettings.Changed += HandleSettingsChanged;
            Game.Manager.GameOver += HandleGameOver;

            racks.Add(WeaponRack.Create(transform.parent, FieldLayout.Armory.position, FieldLayout.Armory.rotation));
            Game.Towers.SiteChanged += RefreshBarrackRacks;

            Equip();
            SoundPlayer.CreateLoop(SoundId.Wind, rig.Head, 0.35f, 1f, 1f, false).Play();
            gameObject.AddComponent<Soundscape>();
        }

        // ---- ITrooperBody -----------------------------------------------------------------------

        public void Respawn(Vector3 position)
        {
            rig.TeleportTo(position);
            rig.FaceDirection(FieldLayout.TrooperSpawn.forward);
            overlay.SetDead(false);
            overlay.Blink();
            deathText.gameObject.SetActive(false);
            SetHandsVisible(true);
        }

        public void OnDeath()
        {
            SuspendActions();
            overlay.SetDead(true);
            deathText.gameObject.SetActive(true);
            SetHandsVisible(false);
        }

        // ---- Frame loop -------------------------------------------------------------------------

        private void Update()
        {
            if (Game.Manager == null) return;
            UpdateStartScreen();

            if (OffHand.Input.MenuDown || WeaponHand.Input.MenuDown)
            {
                if (Game.IsRunning) settings.Toggle();
            }

            if (unit.IsDead)
                deathText.text = $"YOU HAVE FALLEN\n<size=60%>Rising at the chapel in {Mathf.CeilToInt(unit.RespawnRemaining)}</size>";

            if (!Game.IsRunning || settings.IsOpen || unit.IsDead) return;

            float dt = Time.deltaTime;
            HandleSnapTurn();
            teleport.Tick();
            HandleWeaponSwaps();
            weapon?.Tick(dt);
            UpdateHolsterModel();
            overlay.SetDarkness(Game.Events.IsDarknessActive);
            if (EnvironmentController.Instance != null) EnvironmentController.Instance.SetDarkness(Game.Events.IsDarknessActive);
            ConstructionFeedback(dt);
        }

        private void HandleSnapTurn()
        {
            float x = WeaponHand.Input.Stick.x;
            if (!snapLatched && Mathf.Abs(x) > 0.7f)
            {
                snapLatched = true;
                overlay.Blink();
                rig.Turn(Mathf.Sign(x) * SnapTurnDegrees);
            }
            else if (snapLatched && Mathf.Abs(x) < 0.3f)
            {
                snapLatched = false;
            }
        }

        private void HandleWeaponSwaps()
        {
            var hand = WeaponHand;
            if (!hand.Input.GripDown) return;
            Vector3 position = hand.Grip.position;

            foreach (var rack in racks)
            {
                if (rack == null) continue;
                var grabbable = rack.FindGrabbable(position, unit.Arsenal);
                if (grabbable.HasValue)
                {
                    unit.Arsenal.Take(grabbable.Value);
                    hand.Haptic(0.5f, 0.06f);
                    return;
                }
            }

            if (unit.Arsenal.Holstered.HasValue && Vector3.Distance(position, HolsterPosition) < HolsterRadius)
            {
                unit.Arsenal.SwapHolster();
                hand.Haptic(0.5f, 0.06f);
            }
        }

        private Vector3 HolsterPosition
        {
            get
            {
                float side = GameSettings.LeftHanded ? -1f : 1f;
                Vector3 right = Vector3.Cross(Vector3.up, rig.FlatForward);
                float hipHeight = Mathf.Max(0.6f, (rig.Head.position.y - rig.transform.position.y) * 0.55f);
                return rig.FeetPosition + Vector3.up * hipHeight + right * (0.24f * side) + rig.FlatForward * 0.05f;
            }
        }

        private void UpdateHolsterModel()
        {
            var holstered = unit.Arsenal.Holstered;
            if (holstered != holsterModelType)
            {
                if (holsterModel != null) Destroy(holsterModel);
                holsterModel = holstered.HasValue
                    ? VisualFactory.CreateMesh("Holstered", ModelLibrary.Weapon(holstered.Value), transform)
                    : null;
                holsterModelType = holstered;
            }
            if (holsterModel == null) return;
            holsterModel.transform.position = HolsterPosition;
            holsterModel.transform.rotation = Quaternion.LookRotation(Vector3.down + rig.FlatForward * 0.3f, rig.FlatForward);
        }

        private void ConstructionFeedback(float dt)
        {
            var site = Game.Towers.CurrentWorkSite;
            if (site == null) return;
            constructionTick -= dt;
            if (constructionTick > 0f) return;
            constructionTick = ConstructionTickInterval;
            Vector3 point = site.Position + Vector3.up * 1.2f + Random.insideUnitSphere * 0.8f;
            SoundPlayer.PlayAt(SoundId.Construct, point, 0.5f, Random.Range(0.9f, 1.15f));
            Effects.Burst(EffectKind.Sparks, point, 0.4f);
        }

        // ---- Weapons and hands ------------------------------------------------------------------

        private void Equip()
        {
            var type = unit.Arsenal.Active;
            if (weapon != null && equippedType == type) return;
            if (weapon != null) Destroy(weapon.gameObject);
            weapon = Weapon.Create(type, WeaponHand, OffHand);
            equippedType = type;
            WeaponHand.SetModelVisible(type != WeaponType.Sword && type != WeaponType.Bow && type != WeaponType.TarBomb && type != WeaponType.HolyWater);
            OffHand.SetModelVisible(true);
        }

        private void HandleSettingsChanged()
        {
            if (leftHanded == GameSettings.LeftHanded) return;
            leftHanded = GameSettings.LeftHanded;
            hud.Attach(OffHand);
            teleport.Hand = OffHand;
            if (weapon != null) Destroy(weapon.gameObject);
            weapon = null;
            equippedType = null;
            Equip();
        }

        private void SetHandsVisible(bool visible)
        {
            rig.Left.SetModelVisible(visible);
            rig.Right.SetModelVisible(visible);
            if (weapon != null) weapon.gameObject.SetActive(visible);
            if (visible) Equip();
        }

        private void SuspendActions()
        {
            weapon?.Suspend();
            teleport.Cancel();
        }

        // ---- Before the first wave ---------------------------------------------------------------

        /// <summary>
        /// Shows the start screen once the headset has settled (so it lands in front of the player), and keeps
        /// the pointers on while it's up.
        /// </summary>
        private void UpdateStartScreen()
        {
            if (!startScreenShown && !Game.Manager.HasStarted && Game.IsRunning && Time.timeSinceLevelLoad > 0.7f)
            {
                startScreenShown = true;
                startScreen = StartScreen.Create(rig, DescribeStart, CanStart, Game.Manager.StartMatch, settings.Open);
                SetPointersActive(true);
            }
            else if (startScreenShown && startScreen == null && leftPointer.enabled && !settings.IsOpen)
            {
                SetPointersActive(false); // the match has started
            }
        }

        private static bool CanStart() => !Net.NetSession.InMatch || Game.Manager.CommanderReady;

        private static string DescribeStart()
        {
            var manager = Game.Manager;
            string text;
            if (!Net.NetSession.InMatch)
            {
                text = StartScreen.Line(true, "The AI Commander is at the war table");
            }
            else
            {
                string status = string.IsNullOrEmpty(manager.CommanderStatus) ? "getting ready" : manager.CommanderStatus;
                text = StartScreen.Line(true, "The Commander is at the war table") + "\n" +
                       StartScreen.Line(manager.CommanderReady, manager.CommanderReady ? "The Commander is ready" : "Commander: " + status);
            }
            return text + $"\n\nTake a look around and grab a weapon. Either player can press Start; the first wave comes {Game.Balance.firstWaveDelay:0} seconds later.";
        }

        private void SetPointersActive(bool active)
        {
            leftPointer.enabled = active;
            rightPointer.enabled = active;
            leftPointer.AlwaysVisible = active;
            rightPointer.AlwaysVisible = active;
        }

        private void RefreshBarrackRacks(TowerSite site)
        {
            bool shouldHaveRack = site.IsActive && site.Definition.type == TowerType.Barrack;
            barrackRacks.TryGetValue(site, out var existing);
            if (shouldHaveRack && existing == null)
            {
                var rack = WeaponRack.Create(site.transform, site.transform.TransformPoint(new Vector3(2.2f, 0f, 1.6f)), site.transform.rotation);
                barrackRacks[site] = rack;
                racks.Add(rack);
            }
            else if (!shouldHaveRack && existing != null)
            {
                racks.Remove(existing);
                barrackRacks.Remove(site);
                Destroy(existing.gameObject);
            }
        }

        private void HandleGameOver()
        {
            SuspendActions();
            settings.Close();
            weapon?.gameObject.SetActive(false);
            overlay.SetDead(false);
            deathText.gameObject.SetActive(false);
            gameOver = GameOverMenu.Create(rig);
            SetPointersActive(true);
            SoundPlayer.PlayGlobal(SoundId.GameOver, 1f);
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= HandleSettingsChanged;
        }
    }
}
