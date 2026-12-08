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

        /// <summary>
        /// The Watcher's table top, or null. While set, <see cref="Centered"/> menus float over the middle of the map
        /// instead of wherever the player happens to be looking.
        /// </summary>
        public static Transform Table { get; set; }

        /// <summary>
        /// For the big screens (how to play, game over): over the centre of the map for the Watcher, squared to the
        /// table and facing them; in front of the player otherwise (see <see cref="InFrontOf"/>).
        /// </summary>
        public static void Centered(Transform menu, XRRig rig, float distance = 0.75f, float drop = 0.12f, float sideways = 0f)
        {
            if (Table == null)
            {
                InFrontOf(menu, rig, distance, drop, sideways);
                return;
            }
            Vector3 forward = Vector3.ProjectOnPlane(Table.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.0001f) forward = rig.FlatForward;
            forward.Normalize();
            // Left to right it sits on the map's centre line. Front to back it sits over the middle of the map, or
            // nearer the player when the menu is pressed with a fingertip and must stay within arm's reach.
            float headAlong = Vector3.Dot(rig.Head.position - Table.position, forward);
            float along = WithinReach ? Mathf.Min(0f, headAlong + 0.42f) : 0f;
            if (WithinReach) drop = Mathf.Max(drop, 0.28f);
            Vector3 position = Table.position + forward * along;
            position.y = rig.Head.position.y - drop;
            menu.position = position;
            menu.rotation = Quaternion.LookRotation(forward, Vector3.up);
            KeepAboveMinimum(menu);
        }

        /// <param name="sideways">
        /// Metres to the player's right (negative: left), turned back to face them, e.g. so a screen leaves the
        /// map in view.
        /// </param>
        public static void InFrontOf(Transform menu, XRRig rig, float distance = 0.75f, float drop = 0.12f, float sideways = 0f)
        {
            if (WithinReach)
            {
                distance = Mathf.Min(distance, 0.42f);
                drop = Mathf.Max(drop, 0.28f);
            }
            Vector3 forward = rig.FlatForward;
            menu.position = rig.Head.position + forward * distance + Vector3.down * drop;
            menu.rotation = Quaternion.LookRotation(forward, Vector3.up);
            if (sideways != 0f)
            {
                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                menu.position += right * sideways;
                Vector3 facing = menu.position - rig.Head.position;
                facing.y = 0f;
                if (facing.sqrMagnitude > 0.0001f) menu.rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
            }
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
