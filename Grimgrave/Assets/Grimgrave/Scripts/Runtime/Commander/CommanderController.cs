using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Net;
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
        private const float NudgeSpeed = 0.04f;     // m/s, fine-tuning the board alignment
        private const float TurnSpeed = 6f;         // degrees/s
        private const float HeightSpeed = 0.03f;    // m/s
        /// <summary>Hands-only alignment: hold a fingertip this still (metres) for this long (seconds) to mark a point.</summary>
        private const float DwellRadius = 0.008f;
        private const float DwellTime = 1.2f;
        /// <summary>A carried tower moves this many times as far across the map as the hand does.</summary>
        private const float CarryGain = 2.4f;
        /// <summary>How quickly a carried tower catches up with where the hand puts it (1/s): smooth, not floaty.</summary>
        private const float CarryFollow = 30f;
        /// <summary>A bare fingertip within this distance of a piece (board cm) shows that tower's range.</summary>
        private const float FingerHoverRadius = 4f;

        private XRRig rig;
        private WarTable table;
        /// <summary>How far above the table top a menu's bottom edge must stay (metres).</summary>
        private const float MenuClearance = 0.06f;
        private MapView map;
        private TowerMenu towerMenu;
        private SettingsMenu settings;
        private UIPointer leftPointer;
        private UIPointer rightPointer;
        private TextMeshPro prompt;
        private MapSitePiece selected;
        private bool calibrating;
        private bool recentered;
        private PhysicalBoard board;
        private FingerInput fingers;
        private UIButton ledgerSettings;
        private StartScreen startScreen;
        private HowToPlay help;
        private bool startScreenShown;
        /// <summary>Where the war table stands in the strategy room; the real table is lined up with it.</summary>
        private Pose homeTable;
        private float lobbyTimer;

        private enum AlignStep { None, NearLeft, NearRight, FineTune }
        private AlignStep alignStep;
        private Vector3 alignLeft;
        private Pose poseBeforeAlign;
        private float heightBeforeAlign;
        private float promptHideTime;
        private bool alignByFinger;
        private Vector3 dwellPoint;
        private float dwellStart;
        private HandRig dwellHand;

        private HandRig carryingHand;
        private MapSitePiece carried;
        private GameObject carriedModel;
        private Transform placementRing;
        private MeshRenderer placementRenderer;
        private Vector3 carryOrigin;
        // Carrying works in the map's own space (field metres): where the hand and piece were when it was grabbed,
        // and where the piece is drawn now. The piece moves from where it was, by the hand's movement times
        // CarryGain, so a tower can cross the board with a small motion and never jumps into the hand.
        private Vector3 carryHandStart;
        private Vector3 carryPieceStart;
        private Vector3 carryPosition;
        private Vector3 carryField;
        private bool carryValid;

        public static CommanderController Create(SceneLayout layout)
        {
            int mask = ~((1 << Layers.Field) | (1 << Layers.Interactable));
            var seat = FieldLayout.CommanderSeat;
            var rig = XRRig.Create("Commander Rig", seat.position, seat.rotation.eulerAngles.y, mask, true, roomAnchored: true);
            var controller = rig.gameObject.AddComponent<CommanderController>();
            controller.Build(rig, layout);
            return controller;
        }

        private void Build(XRRig owner, SceneLayout layout)
        {
            rig = owner;
            table = layout.WarTable;
            table.Initialize();
            homeTable = new Pose(table.transform.position, table.transform.rotation);
            table.Recenter(rig.Head, rig.transform.position);
            map = table.Map;
            // Menus open low and close (within reach); keep them clear of the (real) table so they stay tappable.
            MenuPlacement.MinimumBottom = () => table != null ? table.Top.position.y + MenuClearance : float.NegativeInfinity;
            MenuPlacement.Table = table.Top; // the big screens (how to play, game over) float over the map
            SoundPlayer.FieldToMap = map.FieldToWorld;
            board = PhysicalBoard.Create(table);

            foreach (var piece in map.SitePieces) piece.Clicked += Select;
            map.Surface.Pressed += point => Game.Pings.Place(map.WorldToField(point));

            towerMenu = TowerMenu.Create(rig.Head);
            towerMenu.Closed += () => SetSelected(null);
            board.PlatformSiteChanged += HandlePlatformSite;
            fingers = FingerInput.Create(rig, map, board);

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
                Recenter = () =>
                {
                    table.Recenter(rig.Head, rig.transform.position);
                    SaveTablePose(false); // kept from now on, but no longer lined up with the real board
                },
                AlignBoard = BeginAlignment
            });

            // Physical pieces are played without controllers, so the settings also open from the left ledger.
            ledgerSettings = table.AddLedgerButton("Settings", () =>
            {
                if (!Game.IsRunning || alignStep != AlignStep.None || calibrating) return;
                settings.Toggle();
            });
            GameSettings.Changed += HandleSettingsChanged;
            HandleSettingsChanged();

            prompt = UIFactory.Text(rig.Head, "", 0.035f, Palette.UIAccent, new Vector3(0, -0.15f, 0.8f), 0.9f, TextAlignmentOptions.Center, 0);
            prompt.gameObject.SetActive(false);

            var placement = VisualFactory.CreateMesh("Placement", ModelLibrary.UnitRing(), map.Content, VisualFactory.Additive(Palette.Valid), Layers.Commander);
            placementRing = placement.transform;
            placementRenderer = placement.GetComponent<MeshRenderer>();
            placement.SetActive(false);

            var notice = EnemyNotice.Create(table, rig.Head);
            notice.HideWhen = () => towerMenu.Site != null || settings.IsOpen || alignStep != AlignStep.None || calibrating;
            Game.Manager.GameOver += HandleGameOver;
            Game.Manager.Started += HandleMatchStarted;
            if (layout.Hearth != null) SoundPlayer.CreateLoop(SoundId.Fireplace, layout.Hearth, 0.45f, 1f, 8f).Play();
        }

        private void Update()
        {
            if (!recentered && Time.timeSinceLevelLoad > 0.6f)
            {
                recentered = true;
                PlaceTable();
            }

            UpdateStartScreen();

            if (promptHideTime > 0f && Time.unscaledTime > promptHideTime && alignStep == AlignStep.None && !calibrating)
            {
                promptHideTime = 0f;
                prompt.gameObject.SetActive(false);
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
            if (alignStep != AlignStep.None)
            {
                UpdateAlignment();
                return;
            }

            // Bare hands press with the fingertip, so their laser (which follows the hand) is hidden.
            leftPointer.Suspended = rig.Left.IsHandTracked;
            rightPointer.Suspended = rig.Right.IsHandTracked;

            if (!Game.IsRunning || settings.IsOpen || !Game.Manager.HasStarted)
            {
                map.ShowRange(null);
                return;
            }
            if (!board.Active)
            {
                // With physical pieces the real pieces move the towers, so the virtual ones stay put.
                UpdateCarry(rig.Left, leftPointer);
                UpdateCarry(rig.Right, rightPointer);
            }
            UpdateRange();
        }

        /// <summary>
        /// A tower's reach shows while it is carried (where it would land), pointed at or touched, or selected.
        /// </summary>
        private void UpdateRange()
        {
            if (carried != null)
            {
                map.ShowRange(carried.Site, carryField, carryValid);
                return;
            }
            var piece = leftPointer.Hovered as MapSitePiece ?? rightPointer.Hovered as MapSitePiece ?? FingerHoveredPiece() ?? selected;
            map.ShowRange(piece != null ? piece.Site : null);
        }

        /// <summary>The piece under a bare fingertip held just above the board, if any.</summary>
        private MapSitePiece FingerHoveredPiece()
        {
            MapSitePiece best = null;
            float bestDistance = FingerHoverRadius;
            foreach (var hand in new[] { rig.Left, rig.Right })
            {
                if (!hand.IsHandTracked || hand.Fingertip == null) continue;
                Vector3 tip = hand.Fingertip.position;
                if (Vector3.Dot(tip - map.Content.position, map.Up) > 0.12f) continue;
                Vector3 field = map.WorldToField(tip);
                foreach (var piece in map.SitePieces)
                {
                    float distance = FieldLayout.FlatDistance(piece.transform.localPosition, field);
                    if (distance >= bestDistance) continue;
                    bestDistance = distance;
                    best = piece;
                }
            }
            return best;
        }

        // ---- Before the first wave ---------------------------------------------------------------

        private void UpdateStartScreen()
        {
            if (Game.Manager.HasStarted || !Game.IsRunning) return;

            // Shown once the table has been placed, to the left so the map stays in view. How to play comes
            // first; the start screen waits behind it until it is closed.
            if (!startScreenShown && recentered)
            {
                startScreenShown = true;
                help = HowToPlay.Create(rig, "HOW TO PLAY: THE WATCHER", HelpPages(), -0.34f);
                help.HideWhen = () => settings.IsOpen || calibrating || alignStep != AlignStep.None;
                startScreen = StartScreen.Create(rig, DescribeStart, CanStart, StartMatch, OpenSettings, -0.34f, OpenHelp);
                startScreen.HideWhen = () => settings.IsOpen || calibrating || alignStep != AlignStep.None || (help != null && help.IsOpen);
            }

            // Online, the Trooper's machine runs the match: keep it told whether the Commander is ready.
            lobbyTimer -= Time.unscaledDeltaTime;
            if (NetSession.IsReplica && lobbyTimer <= 0f)
            {
                lobbyTimer = 0.5f;
                string status = !HelpRead ? "reading how to play" : board.Active ? board.SetupStatus : "ready";
                NetSession.Send(NetCommands.Lobby(board.BoardReady && HelpRead, status));
            }
        }

        private bool HelpRead => help != null && help.Finished;

        /// <summary>
        /// Start opens up once both players have read how to play and the board is set up. The AI Keeper is
        /// always ready; online, the Keeper's machine tells us.
        /// </summary>
        private bool CanStart() => HelpRead && board.BoardReady && (!NetSession.InMatch || Game.Manager.TrooperReady);

        private void OpenHelp()
        {
            if (help == null || alignStep != AlignStep.None || calibrating) return;
            help.Open();
        }

        private HowToPlay.Page[] HelpPages()
        {
            string Key(string t) => HowToPlay.Key(t);
            return new[]
            {
                new HowToPlay.Page("You are the Watcher",
                    "This war table shows the whole graveyard.\n" +
                    $"Your partner, the {Key("Keeper")}, fights below.\n" +
                    $"Together, keep the {Key("chapel")} standing."),
                new HowToPlay.Page("Building towers",
                    $"Each piece on the map is a {Key("ruin")}.\n" +
                    $"Order a tower on it with {Key("gold")}.\n" +
                    "Gold trickles in over time.\n" +
                    "The Keeper walks there to build it."),
                new HowToPlay.Page("Controls", () => board.Active
                    ? $"{Key("Move a real piece")}: its tower follows.\n" +
                      $"{Key("Piece on the gold platform")}: its orders.\n" +
                      $"{Key("Push buttons")} with a fingertip.\n" +
                      $"{Key("Hold a fingertip on the map")}: ping.\n" +
                      $"{Key("Settings")}: button on the table's left."
                    : $"{Key("Trigger on a piece")}: open its orders.\n" +
                      $"{Key("Grip on a piece")}: lift and move it.\n" +
                      $"{Key("Trigger on the map")}: ping the Keeper.\n" +
                      $"{Key("Menu button")}: settings."),
                new HowToPlay.Page("The dead are coming",
                    $"{Key("Flags")} on the map mark the next wave.\n" +
                    "The dead head for the chapel.\n" +
                    "If it falls, the night is lost.\n" +
                    "New enemies come with a short note."),
            };
        }

        private void StartMatch()
        {
            if (NetSession.IsReplica) NetSession.Send(NetCommands.Start());
            else Game.Manager.StartMatch();
        }

        private void OpenSettings()
        {
            if (alignStep != AlignStep.None || calibrating) return;
            CancelCarry();
            settings.Open();
        }

        private string DescribeStart()
        {
            var text = new System.Text.StringBuilder();
            if (NetSession.InMatch)
            {
                bool keeperReady = Game.Manager.TrooperReady;
                text.AppendLine(StartScreen.Line(keeperReady, keeperReady ? "The Keeper is ready" : "The Keeper is reading how to play"));
            }
            else
            {
                text.AppendLine(StartScreen.Line(true, "The AI Keeper is standing by"));
            }
            if (board.Active)
            {
                bool aligned = GameSettings.BoardAligned;
                text.AppendLine(StartScreen.Line(board.HasSignal, board.HasSignal ? "Table camera connected" : "Table camera: start the tracker on the laptop"));
                text.AppendLine(StartScreen.Line(aligned, aligned ? "Map lined up with the board" : "Line the map up: Settings > Align map to board"));
                text.AppendLine(StartScreen.Line(board.BoardReady, board.BoardReady ? "Ruins placed on your pieces" : board.SetupStatus));
            }
            else
            {
                text.AppendLine(StartScreen.Line(true, "Virtual pieces (turn on Physical pieces in Settings to use the real board)"));
            }
            text.Append($"\nEither player can press Start; the first wave comes {Game.Balance.firstWaveDelay:0} seconds later.");
            return text.ToString();
        }

        // ---- Selection --------------------------------------------------------------------------

        private void Select(MapSitePiece piece)
        {
            // Nothing can be ordered until both players are set up and the match has started.
            if (carried != null || settings.IsOpen || !Game.Manager.HasStarted) return;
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

        /// <summary>A piece set on the upgrade platform opens its building's orders; lifting it off closes them.</summary>
        private void HandlePlatformSite(TowerSite site)
        {
            if (site == null)
            {
                if (towerMenu.Site != null) towerMenu.Hide();
                return;
            }
            if (!Game.Manager.HasStarted) return;
            if (settings.IsOpen) settings.Close();
            SetSelected(map.PieceFor(site));
            towerMenu.Show(site, map.FieldToWorld(PhysicalBoard.PlatformCenter), fromPlatform: true);
            SoundPlayer.PlayAt(SoundId.PiecePickup, map.FieldToWorld(PhysicalBoard.PlatformCenter), 0.4f, 1.3f);
        }

        /// <summary>A piece already standing on the upgrade platform at the start opens its orders now.</summary>
        private void HandleMatchStarted()
        {
            if (board.Active && board.PlatformSite != null) HandlePlatformSite(board.PlatformSite);
        }

        private void HandleSettingsChanged()
        {
            ledgerSettings.gameObject.SetActive(board.Active);
            MenuPlacement.WithinReach = board.Active;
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

            // The piece moves from where it was by the hand's movement, scaled up across the board (but not in
            // height), then eases toward that spot so tracking jitter doesn't shake it.
            Vector3 delta = map.Content.InverseTransformPoint(HoldPoint(hand)) - carryHandStart;
            Vector3 target = carryPieceStart + new Vector3(delta.x * CarryGain, delta.y, delta.z * CarryGain);
            float edge = FieldLayout.HalfSize;
            target.x = Mathf.Clamp(target.x, -edge, edge);
            target.z = Mathf.Clamp(target.z, -edge, edge);
            target.y = Mathf.Clamp(target.y, 1.5f, 25f);
            carryPosition = Vector3.Lerp(carryPosition, target, 1f - Mathf.Exp(-CarryFollow * Time.unscaledDeltaTime));

            Vector3 holdPoint = map.Content.TransformPoint(carryPosition);
            carriedModel.transform.position = holdPoint;
            Quaternion facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(hand.Grip.forward, map.Up), map.Up);
            carriedModel.transform.rotation = Quaternion.Slerp(carriedModel.transform.rotation, facing, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));

            carryField = FieldLayout.Flatten(carryPosition);
            carryValid = Game.Towers.ValidatePlacement(carried.Site, carryField, out _);
            placementRing.gameObject.SetActive(true);
            placementRing.localPosition = carryField + Vector3.up * 0.2f;
            placementRing.localScale = Vector3.one * carried.Site.FootprintRadius * 1.3f;
            placementRenderer.sharedMaterial = VisualFactory.Additive(carryValid ? Palette.Valid : Palette.Invalid);

            if (!hand.Input.GripHeld) EndCarry(carryValid ? carryField : carryOrigin);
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

        private static Vector3 HoldPoint(HandRig hand) => hand.Grip.position + hand.Grip.forward * 0.03f;

        private void BeginCarry(HandRig hand, MapSitePiece piece)
        {
            towerMenu.Hide();
            carryingHand = hand;
            carried = piece;
            carryOrigin = piece.Site.Position;
            carryHandStart = map.Content.InverseTransformPoint(HoldPoint(hand));
            carryPieceStart = piece.transform.localPosition + Vector3.up * 3f; // lifted 3 cm off the board
            carryPosition = carryPieceStart;
            carryField = piece.Site.Position;
            carryValid = true;
            piece.Site.BeginMove();
            piece.SetCarried(true);

            var model = ModelLibrary.Tower(piece.Site.Definition.type, piece.Site.Upgrade);
            carriedModel = VisualFactory.CreateMesh("Carried", model.Body, null, null, Layers.Commander);
            carriedModel.transform.localScale = Vector3.one * MapView.Scale * MapSitePiece.PieceScale;
            carriedModel.transform.SetPositionAndRotation(map.Content.TransformPoint(carryPosition), piece.transform.rotation);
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

        // ---- Lining the map up with the real board ----------------------------------------------

        private void BeginAlignment()
        {
            settings.Close();
            if (GameSettings.BoardSize == Vector2.zero)
            {
                ShowPrompt("Start the table tracker on the laptop first,\nso the game knows where the markers are.", 4f);
                return;
            }
            poseBeforeAlign = new Pose(table.transform.position, table.transform.rotation);
            heightBeforeAlign = GameSettings.TableHeight;
            alignStep = AlignStep.NearLeft;
            board.ShowDetections = true;
            alignByFinger = fingers.AnyHandTracked;
            dwellHand = null;
            ShowPrompt(alignByFinger
                ? "Hold a fingertip still on the centre\nof the NEAR-LEFT marker"
                : "Touch the centre of the NEAR-LEFT marker\nwith a controller's tip and pull the trigger", 0f);
            Game.Manager.SetPaused(true);
        }

        private void UpdateAlignment()
        {
            if (alignByFinger)
            {
                UpdateFingerAlignment();
                return;
            }
            HandRig trigger = rig.Left.Input.TriggerDown ? rig.Left : rig.Right.Input.TriggerDown ? rig.Right : null;
            bool cancel = rig.Left.Input.GripDown || rig.Right.Input.GripDown;

            if (cancel)
            {
                table.transform.SetPositionAndRotation(poseBeforeAlign.position, poseBeforeAlign.rotation);
                GameSettings.TableHeight = heightBeforeAlign;
                EndAlignment("Alignment cancelled.");
                return;
            }

            switch (alignStep)
            {
                case AlignStep.NearLeft:
                    if (trigger == null) return;
                    alignLeft = trigger.Aim.position;
                    trigger.Haptic(0.5f, 0.06f);
                    UIPointer.PlayClick();
                    alignStep = AlignStep.NearRight;
                    ShowPrompt("Now the centre of the NEAR-RIGHT marker", 0f);
                    return;

                case AlignStep.NearRight:
                    if (trigger == null) return;
                    Vector3 right = trigger.Aim.position;
                    trigger.Haptic(0.5f, 0.06f);
                    UIPointer.PlayClick();
                    float measured = AlignTo(alignLeft, right);
                    alignStep = AlignStep.FineTune;
                    ShowPrompt($"Markers {measured * 100f:0.0} cm apart (tracker: {GameSettings.BoardSize.x:0.0} cm).\n" +
                               "Touch real pieces: the gold rings should sit under them.\n" +
                               "Left stick: slide   Right stick: turn / height\nTrigger: done   Grip: cancel", 0f);
                    return;

                case AlignStep.FineTune:
                    Vector2 move = rig.Left.Input.Stick;
                    Vector2 turn = rig.Right.Input.Stick;
                    float dt = Time.unscaledDeltaTime;
                    Transform t = table.transform;
                    t.position += (t.right * move.x + t.forward * move.y) * (NudgeSpeed * dt);
                    if (Mathf.Abs(turn.x) > 0.2f) t.RotateAround(table.Top.position, Vector3.up, turn.x * TurnSpeed * dt);
                    if (Mathf.Abs(turn.y) > 0.2f) GameSettings.TableHeight += turn.y * HeightSpeed * dt;
                    if (trigger == null) return;
                    SaveTablePose(true);
                    EndAlignment("Map lined up with the board.");
                    return;
            }
        }

        /// <summary>
        /// Without controllers: a fingertip held still for a moment marks each marker. There are no sticks to
        /// fine-tune with, so the map is saved as soon as both points are in (run it again to redo it).
        /// </summary>
        private void UpdateFingerAlignment()
        {
            HandRig hand = null;
            foreach (var candidate in new[] { rig.Right, rig.Left })
                if (candidate.IsHandTracked && candidate.Fingertip != null) { hand = candidate; break; }
            if (hand == null) return;

            Vector3 tip = hand.Fingertip.position;
            if (hand != dwellHand || Vector3.Distance(tip, dwellPoint) > DwellRadius)
            {
                dwellHand = hand;
                dwellPoint = tip;
                dwellStart = Time.unscaledTime;
                return;
            }
            if (Time.unscaledTime - dwellStart < DwellTime) return;

            Vector3 point = dwellPoint;
            dwellHand = null; // the next point needs a fresh dwell
            UIPointer.PlayClick();
            if (alignStep == AlignStep.NearLeft)
            {
                alignLeft = point;
                alignStep = AlignStep.NearRight;
                ShowPrompt("Now hold it on the centre\nof the NEAR-RIGHT marker", 0f);
                return;
            }
            if (Vector3.Distance(point, alignLeft) < 0.05f) return; // still resting on the first marker
            float measured = AlignTo(alignLeft, point);
            SaveTablePose(true);
            EndAlignment($"Map lined up with the board.\nMarkers {measured * 100f:0.0} cm apart (tracker: {GameSettings.BoardSize.x:0.0} cm).");
        }

        /// <summary>
        /// Places the table so the near-left and near-right markers on the virtual map land on the two touched
        /// points. Returns the measured distance between the touches, as a check on the tracker's board size.
        /// </summary>
        private float AlignTo(Vector3 nearLeft, Vector3 nearRight)
        {
            Vector2 size = GameSettings.BoardSize * MapView.Scale; // board cm -> field m -> table metres
            Vector3 across = Vector3.ProjectOnPlane(nearRight - nearLeft, Vector3.up);
            Quaternion rotation = Quaternion.LookRotation(Vector3.Cross(across.normalized, Vector3.up), Vector3.up);

            float floor = rig.transform.position.y;
            Vector3 middle = (nearLeft + nearRight) * 0.5f;
            Vector3 middleOnTable = new Vector3(0f, 0f, -size.y * 0.5f); // halfway between the near markers, in table space
            Vector3 position = middle - rotation * middleOnTable;
            position.y = floor;
            table.transform.SetPositionAndRotation(position, rotation);
            GameSettings.TableHeight = middle.y - floor;
            return across.magnitude;
        }

        // ---- Keeping the table where it was set up ----------------------------------------------

        /// <summary>
        /// Puts the war table where it was last set up (lined up with the board, recentred or calibrated), so the
        /// setup is only ever done once. The rig is moved so that spot lands on the strategy room's table, which
        /// keeps the room around the player. The first time, the table is placed in front of the player and kept.
        /// </summary>
        private void PlaceTable()
        {
            var saved = GameSettings.TablePose;
            if (saved.HasValue)
            {
                AnchorRigToTable(saved.Value);
                ApplyTablePose(saved.Value);
                return;
            }
            var seat = FieldLayout.CommanderSeat;
            rig.FaceDirection(seat.forward);
            rig.TeleportTo(seat.position);
            table.Recenter(rig.Head, rig.transform.position);
            SaveTablePose(false);
        }

        /// <summary>Turns and moves the rig so a table saved at <paramref name="pose"/> stands at the room's table.</summary>
        private void AnchorRigToTable(Vector3 pose)
        {
            Quaternion rotation = Quaternion.Euler(0f, homeTable.rotation.eulerAngles.y - pose.z, 0f);
            Vector3 position = homeTable.position - rotation * new Vector3(pose.x, 0f, pose.y);
            position.y = rig.transform.position.y;
            rig.transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>Saves where the table stands relative to the player's room (x, z, yaw).</summary>
        private void SaveTablePose(bool alignedToBoard)
        {
            Transform origin = rig.transform;
            Vector3 local = origin.InverseTransformPoint(table.transform.position);
            float yaw = Mathf.DeltaAngle(origin.eulerAngles.y, table.transform.eulerAngles.y);
            GameSettings.SaveTablePose(new Vector3(local.x, local.z, yaw), alignedToBoard);
        }

        private void ApplyTablePose(Vector3 pose)
        {
            Transform origin = rig.transform;
            Vector3 position = origin.TransformPoint(new Vector3(pose.x, 0f, pose.y));
            position.y = origin.position.y;
            table.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, origin.eulerAngles.y + pose.z, 0f));
        }

        private void EndAlignment(string message)
        {
            alignStep = AlignStep.None;
            board.ShowDetections = false;
            Game.Manager.SetPaused(false);
            ShowPrompt(message, 2.5f);
        }

        private void ShowPrompt(string text, float seconds)
        {
            prompt.text = text;
            prompt.gameObject.SetActive(true);
            promptHideTime = seconds > 0f ? Time.unscaledTime + seconds : 0f;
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
            GameSettings.Changed -= HandleSettingsChanged;
            if (Game.Manager != null)
            {
                Game.Manager.Started -= HandleMatchStarted;
                Game.Manager.GameOver -= HandleGameOver;
            }
            MenuPlacement.WithinReach = false;
            MenuPlacement.MinimumBottom = null;
            MenuPlacement.Table = null;
        }
    }
}
