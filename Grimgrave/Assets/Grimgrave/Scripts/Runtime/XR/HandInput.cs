using UnityEngine;

namespace Grimgrave.XR
{
    public enum Hand
    {
        Left,
        Right
    }

    /// <summary>
    /// One controller's buttons for the current frame, with press and release edges.
    /// Analogue trigger and grip use hysteresis so they do not chatter around the threshold.
    /// </summary>
    public sealed class HandInput
    {
        private const float PressThreshold = 0.6f;
        private const float ReleaseThreshold = 0.35f;

        public float Trigger { get; private set; }
        public float Grip { get; private set; }
        public Vector2 Stick { get; private set; }

        public bool TriggerHeld { get; private set; }
        public bool GripHeld { get; private set; }
        public bool PrimaryHeld { get; private set; }
        public bool SecondaryHeld { get; private set; }
        public bool MenuHeld { get; private set; }

        public bool TriggerDown { get; private set; }
        public bool TriggerUp { get; private set; }
        public bool GripDown { get; private set; }
        public bool GripUp { get; private set; }
        public bool PrimaryDown { get; private set; }
        public bool SecondaryDown { get; private set; }
        public bool MenuDown { get; private set; }

        public void Set(float trigger, float grip, Vector2 stick, bool primary, bool secondary, bool menu)
        {
            Trigger = trigger;
            Grip = grip;
            Stick = stick;

            bool triggerHeld = TriggerHeld ? trigger > ReleaseThreshold : trigger > PressThreshold;
            bool gripHeld = GripHeld ? grip > ReleaseThreshold : grip > PressThreshold;

            TriggerDown = triggerHeld && !TriggerHeld;
            TriggerUp = !triggerHeld && TriggerHeld;
            GripDown = gripHeld && !GripHeld;
            GripUp = !gripHeld && GripHeld;
            PrimaryDown = primary && !PrimaryHeld;
            SecondaryDown = secondary && !SecondaryHeld;
            MenuDown = menu && !MenuHeld;

            TriggerHeld = triggerHeld;
            GripHeld = gripHeld;
            PrimaryHeld = primary;
            SecondaryHeld = secondary;
            MenuHeld = menu;
        }
    }
}
