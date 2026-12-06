using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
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
            public InputAction Trigger, Grip, Stick, Primary, Secondary, Menu, HandTracked;
        }

        public static XRRig Create(string name, Vector3 position, float yaw, int cullingMask, bool seated)
        {
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            var rig = root.AddComponent<XRRig>();
            rig.Build(cullingMask, seated);
            return rig;
        }

        private void Build(int cullingMask, bool seated)
        {
            var head = new GameObject("Head");
            head.transform.SetParent(transform, false);
            head.tag = "MainCamera";
            Camera = head.AddComponent<Camera>();
            Camera.nearClipPlane = 0.02f;
            Camera.farClipPlane = 220f;
            Camera.cullingMask = cullingMask;
            Camera.clearFlags = CameraClearFlags.Skybox;
            Camera.backgroundColor = Color.black;
            head.AddComponent<AudioListener>();
            AddDriver(head, "<XRHMD>/centerEyePosition", "<XRHMD>/centerEyeRotation");

            Left = BuildHand(Hand.Left, "LeftHand");
            Right = BuildHand(Hand.Right, "RightHand");

            foreach (var action in actions) action.Enable();

            if (!XRSettings.isDeviceActive)
            {
                foreach (var driver in drivers) driver.enabled = false;
                simulator = gameObject.AddComponent<DesktopSimulator>();
                simulator.Initialize(this, seated ? SimulatedSeatedHeight : SimulatedStandingHeight);
            }
            else
            {
                SetFloorTracking();
            }
        }

        private HandRig BuildHand(Hand hand, string usage)
        {
            var grip = new GameObject($"{hand} Grip");
            grip.transform.SetParent(transform, false);
            AddDriver(grip, $"<XRController>{{{usage}}}/devicePosition", $"<XRController>{{{usage}}}/deviceRotation");

            var aim = new GameObject($"{hand} Aim");
            aim.transform.SetParent(transform, false);
            AddDriver(aim, $"<XRController>{{{usage}}}/pointerPosition", $"<XRController>{{{usage}}}/pointerRotation");

            // With the controllers put down, OpenXR's hand interaction profile tracks the hand itself; its poke
            // pose is the index fingertip.
            var poke = new GameObject($"{hand} Fingertip");
            poke.transform.SetParent(transform, false);
            AddDriver(poke, $"<HandInteraction>{{{usage}}}/pokePosition", $"<HandInteraction>{{{usage}}}/pokeRotation");

            handActions[hand] = new HandActions
            {
                Trigger = Bind($"{hand}Trigger", InputActionType.Value, $"<XRController>{{{usage}}}/trigger"),
                Grip = Bind($"{hand}Grip", InputActionType.Value, $"<XRController>{{{usage}}}/grip"),
                Stick = Bind($"{hand}Stick", InputActionType.Value, $"<XRController>{{{usage}}}/thumbstick",
                    $"<XRController>{{{usage}}}/primary2DAxis"),
                Primary = Bind($"{hand}Primary", InputActionType.Button, $"<XRController>{{{usage}}}/primaryButton"),
                Secondary = Bind($"{hand}Secondary", InputActionType.Button, $"<XRController>{{{usage}}}/secondaryButton"),
                Menu = Bind($"{hand}Menu", InputActionType.Button, $"<XRController>{{{usage}}}/menu",
                    $"<XRController>{{{usage}}}/menuButton"),
                HandTracked = Bind($"{hand}HandTracked", InputActionType.Button, $"<HandInteraction>{{{usage}}}/isTracked")
            };

            var handRig = grip.AddComponent<HandRig>();
            handRig.Initialize(hand, aim.transform, transform, 0);
            handRig.Fingertip = poke.transform;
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

        private static void SetFloorTracking()
        {
            var subsystems = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            foreach (var subsystem in subsystems)
                subsystem.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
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
            GetHand(hand).IsHandTracked = a.HandTracked.IsPressed();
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

        private void OnDestroy()
        {
            foreach (var action in actions)
            {
                action.Disable();
                action.Dispose();
            }
        }
    }
}
