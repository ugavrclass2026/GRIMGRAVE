using System.Collections.Generic;
using Grimgrave.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace Grimgrave.XR
{
    /// <summary>
    /// A minimal OpenXR rig built in code: a floor-level origin, a tracked head camera and two tracked hands.
    /// Without a headset (in the editor) it falls back to a mouse-and-keyboard simulator.
    /// </summary>
    public sealed class XRRig : MonoBehaviour
    {
        private const float SimulatedStandingHeight = 1.65f;
        private const float SimulatedSeatedHeight = 1.2f;

        private readonly List<InputAction> actions = new List<InputAction>();
        private readonly Dictionary<Hand, HandActions> handActions = new Dictionary<Hand, HandActions>();
        private readonly List<TrackedPoseDriver> drivers = new List<TrackedPoseDriver>();
        private DesktopSimulator simulator;
        private bool ignoringHands;

        public Camera Camera { get; private set; }
        public Transform Head => Camera.transform;
        public HandRig Left { get; private set; }
        public HandRig Right { get; private set; }
        public bool IsSimulated => simulator != null;

        public HandRig GetHand(Hand hand) => hand == Hand.Left ? Left : Right;

        /// <summary>The head's position projected onto the floor.</summary>
        public Vector3 FeetPosition => new Vector3(Head.position.x, transform.position.y, Head.position.z);

        public Vector3 FlatForward
        {
            get
            {
                Vector3 forward = Vector3.ProjectOnPlane(Head.forward, Vector3.up);
                return forward.sqrMagnitude > 0.0001f ? forward.normalized : transform.forward;
            }
        }

        private sealed class HandActions
        {
            public InputAction Trigger, Grip, Stick, Primary, Secondary, Menu;
        }

        /// <param name="handTracking">
        /// Whether bare hands are used at all. Only the Watcher plays without controllers; for everyone else the
        /// hands are ignored, so putting a controller down (or the headset switching to hands) changes nothing.
        /// </param>
        /// <param name="roomAnchored">
        /// Track against the headset's fixed room space (its boundary) instead of where the headset was when the app
        /// started. Positions saved in this space, like the Watcher's real table, stay put across restarts.
        /// </param>
        public static XRRig Create(string name, Vector3 position, float yaw, int cullingMask, bool seated, bool handTracking = true,
            bool roomAnchored = false)
        {
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var rig = root.AddComponent<XRRig>();
            rig.Build(cullingMask, seated, handTracking, roomAnchored);
            return rig;
        }

        private void Build(int cullingMask, bool seated, bool handTracking, bool roomAnchored)
        {
            var head = new GameObject("Head");
            head.transform.SetParent(transform, false);
            head.tag = "MainCamera";
            Camera = head.AddComponent<Camera>();
            Camera.nearClipPlane = 0.02f;
            Camera.farClipPlane = 220f;
            Camera.cullingMask = cullingMask & ~(1 << Layers.UI);
            Camera.clearFlags = CameraClearFlags.Skybox;
            Camera.backgroundColor = Color.black;
            AddMenuOverlay(head.transform, cullingMask);
            head.AddComponent<AudioListener>();
            AddDriver(head, "<XRHMD>/centerEyePosition", "<XRHMD>/centerEyeRotation");

            Left = BuildHand(Hand.Left, "LeftHand");
            Right = BuildHand(Hand.Right, "RightHand");

            foreach (var action in actions) action.Enable();
            if (handTracking) HandSkeleton.Create(this);
            else IgnoreHands();

            if (!XRSettings.isDeviceActive)
            {
                foreach (var driver in drivers) driver.enabled = false;
                simulator = gameObject.AddComponent<DesktopSimulator>();
                simulator.Initialize(this, seated ? SimulatedSeatedHeight : SimulatedStandingHeight);
            }
            else
            {
                SetFloorTracking(roomAnchored);
            }
        }

        /// <summary>
        /// Menus are drawn by a stacked overlay camera after the world, so a menu opened next to a table, a
        /// tower or a tree is never cut into by it.
        /// </summary>
        private void AddMenuOverlay(Transform head, int cullingMask)
        {
            var go = new GameObject("Menu Overlay");
            go.transform.SetParent(head, false);
            var overlay = go.AddComponent<Camera>();
            overlay.cullingMask = cullingMask & (1 << Layers.UI);
            overlay.nearClipPlane = Camera.nearClipPlane;
            overlay.farClipPlane = 20f;
            overlay.clearFlags = CameraClearFlags.Depth;
            overlay.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Overlay;
            Camera.GetUniversalAdditionalCameraData().cameraStack.Add(overlay);
        }

        private HandRig BuildHand(Hand hand, string usage)
        {
            var grip = new GameObject($"{hand} Grip");
            grip.transform.SetParent(transform, false);
            AddDriver(grip, $"<XRController>{{{usage}}}/devicePosition", $"<XRController>{{{usage}}}/deviceRotation");

            var aim = new GameObject($"{hand} Aim");
            aim.transform.SetParent(transform, false);
            AddDriver(aim, $"<XRController>{{{usage}}}/pointerPosition", $"<XRController>{{{usage}}}/pointerRotation");

            // With the controllers put down, HandSkeleton keeps this on the tracked index fingertip.
            var fingertip = new GameObject($"{hand} Fingertip");
            fingertip.transform.SetParent(transform, false);

            handActions[hand] = new HandActions
            {
                Trigger = Bind($"{hand}Trigger", InputActionType.Value, $"<XRController>{{{usage}}}/trigger"),
                Grip = Bind($"{hand}Grip", InputActionType.Value, $"<XRController>{{{usage}}}/grip"),
                Stick = Bind($"{hand}Stick", InputActionType.Value, $"<XRController>{{{usage}}}/thumbstick",
                    $"<XRController>{{{usage}}}/primary2DAxis"),
                Primary = Bind($"{hand}Primary", InputActionType.Button, $"<XRController>{{{usage}}}/primaryButton"),
                Secondary = Bind($"{hand}Secondary", InputActionType.Button, $"<XRController>{{{usage}}}/secondaryButton"),
                Menu = Bind($"{hand}Menu", InputActionType.Button, $"<XRController>{{{usage}}}/menu",
                    $"<XRController>{{{usage}}}/menuButton")
            };

            var handRig = grip.AddComponent<HandRig>();
            handRig.Initialize(hand, aim.transform, transform, 0);
            handRig.Fingertip = fingertip.transform;
            return handRig;
        }

        private InputAction Bind(string name, InputActionType type, params string[] bindings)
        {
            var action = new InputAction(name, type);
            foreach (var binding in bindings) action.AddBinding(binding);
            actions.Add(action);
            return action;
        }

        private void AddDriver(GameObject target, string position, string rotation)
        {
            var driver = target.AddComponent<TrackedPoseDriver>();
            var positionAction = new InputAction($"{target.name} Position", InputActionType.Value, position);
            var rotationAction = new InputAction($"{target.name} Rotation", InputActionType.Value, rotation);
            actions.Add(positionAction);
            actions.Add(rotationAction);
            driver.positionInput = new InputActionProperty(positionAction);
            driver.rotationInput = new InputActionProperty(rotationAction);
            driver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            driver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
            drivers.Add(driver);
        }

        /// <summary>
        /// Floor-level tracking. OpenXR's default floor space is re-centred on the headset every time the app
        /// starts (and whenever the player recentres), so anything placed against the real room would drift
        /// between sessions. With recentring off, Unity uses the headset's stage space instead: fixed to the
        /// room's boundary, the same every launch.
        /// </summary>
        private static void SetFloorTracking(bool roomAnchored)
        {
            bool allowRecentering = !roomAnchored;
            bool spaceChanged = false;
            try
            {
                if (UnityEngine.XR.OpenXR.OpenXRSettings.AllowRecentering != allowRecentering)
                {
                    UnityEngine.XR.OpenXR.OpenXRSettings.SetAllowRecentering(allowRecentering);
                    spaceChanged = true;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Grimgrave] Couldn't change the tracking space: {e.Message}");
            }

            var subsystems = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            foreach (var subsystem in subsystems)
            {
                // Setting the mode it already has does nothing, so step off floor and back to pick up the new space.
                if (spaceChanged && subsystem.GetTrackingOriginMode() == TrackingOriginModeFlags.Floor)
                    subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Device);
                subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
            }
        }

        private void Update()
        {
            if (simulator != null)
            {
                simulator.Tick();
                return;
            }
            Read(Hand.Left, Left.Input);
            Read(Hand.Right, Right.Input);
        }

        private void Read(Hand hand, HandInput input)
        {
            var a = handActions[hand];
            input.Set(a.Trigger.ReadValue<float>(), a.Grip.ReadValue<float>(), a.Stick.ReadValue<Vector2>(),
                a.Primary.IsPressed(), a.Secondary.IsPressed(), a.Menu.IsPressed());
        }

        /// <summary>Moves the rig so the player's feet land on <paramref name="feet"/>.</summary>
        public void TeleportTo(Vector3 feet)
        {
            Vector3 offset = feet - FeetPosition;
            transform.position += new Vector3(offset.x, 0f, offset.z);
        }

        /// <summary>Turns the rig about the player's head.</summary>
        public void Turn(float degrees)
        {
            transform.RotateAround(new Vector3(Head.position.x, 0f, Head.position.z), Vector3.up, degrees);
        }

        /// <summary>Turns the rig so the player's view faces the given flat direction.</summary>
        public void FaceDirection(Vector3 direction)
        {
            float current = Vector3.SignedAngle(FlatForward, direction, Vector3.up);
            Turn(current);
        }

        // ---- Controllers only ---------------------------------------------------------------------

        /// <summary>
        /// The hand-interaction profile presents tracked hands as a controller, so without this the grip and aim
        /// poses would jump to a bare hand whenever a controller is put down. Switching that device off keeps
        /// this rig on the real controllers only.
        /// </summary>
        private void IgnoreHands()
        {
            ignoringHands = true;
            foreach (var device in InputSystem.devices) DisableIfHand(device);
            InputSystem.onDeviceChange += HandleDeviceChange;
        }

        private static bool IsHandDevice(UnityEngine.InputSystem.InputDevice device) =>
            device.layout != null && device.layout.Contains("HandInteraction");

        private static void DisableIfHand(UnityEngine.InputSystem.InputDevice device)
        {
            if (device.enabled && IsHandDevice(device)) InputSystem.DisableDevice(device);
        }

        private static void HandleDeviceChange(UnityEngine.InputSystem.InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected || change == InputDeviceChange.Enabled)
                DisableIfHand(device);
        }

        private void OnDestroy()
        {
            if (ignoringHands)
            {
                InputSystem.onDeviceChange -= HandleDeviceChange;
                foreach (var device in InputSystem.devices)
                    if (!device.enabled && IsHandDevice(device)) InputSystem.EnableDevice(device);
            }
            foreach (var action in actions)
            {
                action.Disable();
                action.Dispose();
            }
        }
    }
}
