using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Towers;
using Grimgrave.UI;
using Grimgrave.Visuals;
using Grimgrave.World;
using Grimgrave.XR;
using TMPro;
using UnityEngine;

namespace Grimgrave.Commander
{
    /// <summary>
    /// The local player as the commander: seated at the war table in the strategy room. Points at pieces to
    /// give orders, grips them to move towers, pings the map and calibrates the table to the real one.
    /// </summary>
    public sealed class CommanderController : MonoBehaviour
    {
        private const float GrabReach = 0.07f;
        private const float CalibrationOffset = 0.035f;

        private XRRig rig;
        private WarTable table;
        private MapView map;
        private TowerMenu towerMenu;
        private SettingsMenu settings;
        private UIPointer leftPointer;
        private UIPointer rightPointer;
        private TextMeshPro prompt;
        private MapSitePiece selected;
        private bool calibrating;
        private bool recentered;

        private HandRig carryingHand;
        private MapSitePiece carried;
        private GameObject carriedModel;
        private Transform placementRing;
        private MeshRenderer placementRenderer;
        private Vector3 carryOrigin;

        public static CommanderController Create()
        {
            int mask = ~((1 << Layers.Field) | (1 << Layers.Interactable));
            var rig = XRRig.Create("Commander Rig", FieldLayout.StrategyRoomPosition + new Vector3(0f, 0f, -0.8f), 0f, mask, true);
            var controller = rig.gameObject.AddComponent<CommanderController>();
            controller.Build(rig);
            return controller;
        }

        private void Build(XRRig owner)
        {
            rig = owner;
            var roomRoot = new GameObject("Strategy Room Root").transform;
            roomRoot.position = FieldLayout.StrategyRoomPosition;
            StrategyRoomBuilder.Build(roomRoot);

            table = WarTable.Create(roomRoot);
            table.Recenter(rig.Head, rig.transform.position);
            map = table.Map;
            SoundPlayer.FieldToMap = map.FieldToWorld;

            foreach (var piece in map.SitePieces) piece.Clicked += Select;
            map.Surface.Pressed += point => Game.Pings.Place(map.WorldToField(point));

            towerMenu = TowerMenu.Create(rig.Head);
            towerMenu.Closed += () => SetSelected(null);

            int pointerMask = Layers.PointerMask;
            leftPointer = UIPointer.Attach(rig.Left, pointerMask);
            rightPointer = UIPointer.Attach(rig.Right, pointerMask);
            leftPointer.AlwaysVisible = true;
            rightPointer.AlwaysVisible = true;

            settings = SettingsMenu.Create(rig, new SettingsMenu.Options
            {
                InGame = true,
                Role = PlayerRole.Commander,
                Calibrate = BeginCalibration,
                Recenter = () => table.Recenter(rig.Head, rig.transform.position)
            });

            prompt = UIFactory.Text(rig.Head, "", 0.035f, Palette.UIAccent, new Vector3(0, -0.15f, 0.8f), 0.9f, TextAlignmentOptions.Center, 0);
            prompt.gameObject.SetActive(false);

            var placement = VisualFactory.CreateMesh("Placement", ModelLibrary.UnitRing(), map.Content, VisualFactory.Additive(Palette.Valid), Layers.Commander);
            placementRing = placement.transform;
            placementRenderer = placement.GetComponent<MeshRenderer>();
            placement.SetActive(false);

            Game.Manager.GameOver += HandleGameOver;
            var hearth = SoundPlayer.CreateLoop(SoundId.Fireplace, roomRoot, 0.45f, 1f, 8f);
            hearth.transform.localPosition = new Vector3(-3.1f, 0.5f, 0.4f);
            hearth.Play();
        }

        private void Update()
        {
            if (!recentered && Time.timeSinceLevelLoad > 0.6f)
            {
                recentered = true;
                table.Recenter(rig.Head, rig.transform.position);
            }

            if ((rig.Left.Input.MenuDown || rig.Right.Input.MenuDown) && Game.IsRunning)
            {
                CancelCarry();
                settings.Toggle();
            }

            if (calibrating)
            {
                UpdateCalibration();
                return;
            }

            if (!Game.IsRunning || settings.IsOpen) return;
            UpdateCarry(rig.Left, leftPointer);
            UpdateCarry(rig.Right, rightPointer);
            map.ShowRange(selected != null ? selected.Site : null);
        }

        // ---- Selection --------------------------------------------------------------------------

        private void Select(MapSitePiece piece)
        {
            if (carried != null || settings.IsOpen) return;
            SetSelected(piece);
            towerMenu.Show(piece.Site, piece.transform.position);
            SoundPlayer.PlayAt(SoundId.PiecePickup, piece.transform.position, 0.4f, 1.3f);
        }

        private void SetSelected(MapSitePiece piece)
        {
            if (selected != null) selected.IsSelected = false;
            selected = piece;
            if (selected != null) selected.IsSelected = true;
        }

        // ---- Carrying towers --------------------------------------------------------------------

        private void UpdateCarry(HandRig hand, UIPointer pointer)
        {
            if (carried == null && hand.Input.GripDown)
            {
                var piece = FindGrabbable(hand, pointer);
                if (piece != null) BeginCarry(hand, piece);
                return;
            }
            if (carried == null || carryingHand != hand) return;

            Vector3 holdPoint = hand.Grip.position + hand.Grip.forward * 0.03f;
            carriedModel.transform.position = holdPoint;
            carriedModel.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(hand.Grip.forward, map.Up), map.Up);

            Vector3 field = map.WorldToField(holdPoint);
            bool valid = Game.Towers.ValidatePlacement(carried.Site, field, out _);
            placementRing.gameObject.SetActive(true);
            placementRing.localPosition = field + Vector3.up * 0.2f;
            placementRing.localScale = Vector3.one * carried.Site.FootprintRadius * 1.3f;
            placementRenderer.sharedMaterial = VisualFactory.Additive(valid ? Palette.Valid : Palette.Invalid);

            if (!hand.Input.GripHeld) EndCarry(valid ? field : carryOrigin);
        }

        private MapSitePiece FindGrabbable(HandRig hand, UIPointer pointer)
        {
            MapSitePiece best = null;
            float bestDistance = GrabReach;
            foreach (var piece in map.SitePieces)
            {
                if (!piece.Site.CanMove) continue;
                float distance = Vector3.Distance(hand.Grip.position, piece.transform.position + map.Up * 0.03f);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = piece;
                }
            }
            if (best == null && pointer.Hovered is MapSitePiece pointed && pointed.Site.CanMove) best = pointed;
            return best;
        }

        private void BeginCarry(HandRig hand, MapSitePiece piece)
        {
            towerMenu.Hide();
            carryingHand = hand;
            carried = piece;
            carryOrigin = piece.Site.Position;
            piece.Site.BeginMove();
            piece.SetCarried(true);

            var model = ModelLibrary.Tower(piece.Site.Definition.type, piece.Site.Upgrade);
            carriedModel = VisualFactory.CreateMesh("Carried", model.Body, null, null, Layers.Commander);
            carriedModel.transform.localScale = Vector3.one * MapView.Scale * MapSitePiece.PieceScale;
            hand.Haptic(0.4f, 0.05f);
            SoundPlayer.PlayAt(SoundId.PiecePickup, hand.Grip.position, 0.7f);
        }

        private void EndCarry(Vector3 field)
        {
            var site = carried.Site;
            site.EndMove(field);
            carried.SetCarried(false);
            carried.Rebuild();
            Destroy(carriedModel);
            carryingHand.Haptic(0.5f, 0.06f);
            SoundPlayer.PlayAt(SoundId.PieceDrop, map.FieldToWorld(field), 0.8f);
            placementRing.gameObject.SetActive(false);
            carried = null;
            carryingHand = null;
        }

        private void CancelCarry()
        {
            if (carried != null) EndCarry(carryOrigin);
        }

        // ---- Table calibration ------------------------------------------------------------------

        private void BeginCalibration()
        {
            settings.Close();
            calibrating = true;
            prompt.gameObject.SetActive(true);
            prompt.text = "Rest a controller flat on your real table\nand pull its trigger";
            Game.Manager.SetPaused(true);
        }

        private void UpdateCalibration()
        {
            foreach (var hand in new[] { rig.Left, rig.Right })
            {
                if (!hand.Input.TriggerDown) continue;
                float height = hand.Grip.position.y - rig.transform.position.y - CalibrationOffset;
                GameSettings.TableHeight = height;
                calibrating = false;
                prompt.gameObject.SetActive(false);
                Game.Manager.SetPaused(false);
                hand.Haptic(0.6f, 0.1f);
                UIPointer.PlayClick();
                return;
            }
        }

        private void HandleGameOver()
        {
            CancelCarry();
            towerMenu.Hide();
            settings.Close();
            GameOverMenu.Create(rig);
            SoundPlayer.PlayGlobal(SoundId.GameOver, 1f);
        }

        private void OnDestroy()
        {
            SoundPlayer.FieldToMap = null;
        }
    }
}
