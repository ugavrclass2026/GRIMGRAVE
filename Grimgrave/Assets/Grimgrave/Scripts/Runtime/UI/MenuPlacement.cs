using Grimgrave.XR;
using UnityEngine;

namespace Grimgrave.UI
{
    /// <summary>Shared placement helper for menus that appear in front of the player.</summary>
    public static class MenuPlacement
    {
        public static void InFrontOf(Transform menu, XRRig rig, float distance = 0.75f, float drop = 0.12f)
        {
            Vector3 forward = rig.FlatForward;
            menu.position = rig.Head.position + forward * distance + Vector3.down * drop;
            menu.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }
    }
}
