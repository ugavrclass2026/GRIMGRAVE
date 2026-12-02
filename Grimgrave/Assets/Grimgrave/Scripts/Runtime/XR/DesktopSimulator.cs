using UnityEngine;
using UnityEngine.InputSystem;

namespace Grimgrave.XR
{
    /// <summary>
    /// Drives the rig from mouse and keyboard when no headset is connected, so both roles can be tried in the
    /// editor. Hold right mouse to look, WASD to walk, left mouse for the right trigger, E/Q for right/left grip,
    /// F for the left trigger (draws back the left hand), R/T for A/B, V to swing the right hand, Tab for menu.
    /// </summary>
    public sealed class DesktopSimulator : MonoBehaviour
    {
        private static readonly Vector3 RightHandRest = new Vector3(0.22f, -0.28f, 0.45f);
        private static readonly Vector3 LeftHandRest = new Vector3(-0.22f, -0.28f, 0.45f);
        private const float LookSensitivity = 0.15f;
        private const float WalkSpeed = 3f;

        private XRRig rig;
        private float eyeHeight;
        private float yaw;
        private float pitch;
        private float draw;
        private float swing;

        public void Initialize(XRRig owner, float height)
        {
            rig = owner;
            eyeHeight = height;
        }

        public void Tick()
        {
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            float dt = Time.unscaledDeltaTime;

            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yaw += delta.x * LookSensitivity;
                pitch = Mathf.Clamp(pitch - delta.y * LookSensitivity, -80f, 80f);
            }

            var head = rig.Head;
            head.localPosition = new Vector3(head.localPosition.x, eyeHeight, head.localPosition.z);
            head.localRotation = Quaternion.Euler(pitch, yaw, 0f);

            if (keyboard != null)
            {
                Vector3 move = Vector3.zero;
                if (keyboard.wKey.isPressed) move += Vector3.forward;
                if (keyboard.sKey.isPressed) move += Vector3.back;
                if (keyboard.aKey.isPressed) move += Vector3.left;
                if (keyboard.dKey.isPressed) move += Vector3.right;
                Vector3 flat = Quaternion.Euler(0f, yaw, 0f) * move;
                head.localPosition += flat * (WalkSpeed * dt);
            }

            bool leftTrigger = keyboard != null && keyboard.fKey.isPressed;
            draw = Mathf.MoveTowards(draw, leftTrigger ? 1f : 0f, dt * 2.5f);
            bool swinging = keyboard != null && keyboard.vKey.isPressed;
            swing = swinging ? swing + dt * 9f : 0f;

            Vector3 rightOffset = RightHandRest + (swinging ? new Vector3(Mathf.Sin(swing) * 0.45f, Mathf.Cos(swing) * 0.15f, 0.1f) : Vector3.zero);
            Vector3 leftOffset = LeftHandRest + new Vector3(0.2f * draw, 0.05f * draw, -0.45f * draw);
            PlaceHand(rig.Right, rightOffset);
            PlaceHand(rig.Left, leftOffset);

            bool menu = keyboard != null && (keyboard.tabKey.isPressed || keyboard.escapeKey.isPressed);
            rig.Right.Input.Set(
                mouse != null && mouse.leftButton.isPressed ? 1f : 0f,
                keyboard != null && keyboard.eKey.isPressed ? 1f : 0f,
                new Vector2(keyboard != null && keyboard.rightArrowKey.isPressed ? 1f : keyboard != null && keyboard.leftArrowKey.isPressed ? -1f : 0f, 0f),
                keyboard != null && keyboard.rKey.isPressed,
                keyboard != null && keyboard.tKey.isPressed,
                false);
            rig.Left.Input.Set(
                leftTrigger ? 1f : 0f,
                keyboard != null && keyboard.qKey.isPressed ? 1f : 0f,
                Vector2.zero,
                false,
                false,
                menu);
        }

        private void PlaceHand(HandRig hand, Vector3 offset)
        {
            var head = rig.Head;
            hand.transform.localPosition = head.localPosition + head.localRotation * offset;
            hand.transform.localRotation = head.localRotation;
            hand.Aim.localPosition = hand.transform.localPosition;
            hand.Aim.localRotation = head.localRotation;
        }
    }
}
