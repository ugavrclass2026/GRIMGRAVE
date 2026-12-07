using System;
using Grimgrave.XR;
using UnityEngine;

namespace Grimgrave.UI
{
    /// <summary>Shared placement helper for menus that appear in front of the player.</summary>
    public static class MenuPlacement
    {
        /// <summary>Menus are tapped with a fingertip (physical pieces), so they open within arm's reach.</summary>
        public static bool WithinReach { get; set; }

        /// <summary>
        /// The lowest height (world y) a menu's bottom edge may sit at, or null for no limit. The Watcher sets it
        /// just above the table top, so a tall menu is lifted instead of sinking into the real table.
        /// </summary>
        public static Func<float> MinimumBottom { get; set; }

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
            KeepAboveMinimum(menu);
        }

        /// <summary>Lifts the menu until its lowest point clears <see cref="MinimumBottom"/>.</summary>
        public static void KeepAboveMinimum(Transform menu)
        {
            if (MinimumBottom == null) return;
            float lowest = LowestPoint(menu);
            if (float.IsPositiveInfinity(lowest)) return;
            float minimum = MinimumBottom();
            if (lowest < minimum) menu.position += Vector3.up * (minimum - lowest);
        }

        // Uses mesh bounds rather than renderer bounds, so it also works while the menu is still inactive.
        private static float LowestPoint(Transform menu)
        {
            float lowest = float.PositiveInfinity;
            foreach (var filter in menu.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || mesh.vertexCount == 0) continue;
                Bounds b = mesh.bounds;
                Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3(
                        (i & 1) == 0 ? b.min.x : b.max.x,
                        (i & 2) == 0 ? b.min.y : b.max.y,
                        (i & 4) == 0 ? b.min.z : b.max.z);
                    lowest = Mathf.Min(lowest, toWorld.MultiplyPoint3x4(corner).y);
                }
            }
            return lowest;
        }
    }
}
