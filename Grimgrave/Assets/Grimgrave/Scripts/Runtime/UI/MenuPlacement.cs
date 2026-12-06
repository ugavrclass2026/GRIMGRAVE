using Grimgrave.XR;
using UnityEngine;

namespace Grimgrave.UI
{
    /// <summary>Shared placement helper for menus that appear in front of the player.</summary>
    public static class MenuPlacement
    {
        /// <summary>Menus are tapped with a fingertip (physical pieces), so they open within arm's reach.</summary>
        public static bool WithinReach { get; set; }

        public static void InFrontOf(Transform menu, XRRig rig, float distance = 0.75f, float drop = 0.12f)
        {
            if (WithinReach)
            {
                distance = Mathf.Min(distance, 0.42f);
                drop = Mathf.Max(drop, 0.28f);
            }
            Vector3 forward = rig.FlatForward;
            menu.position = rig.Head.position + forward * distance + Vector3.down * drop;
            menu.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }
    }
}
