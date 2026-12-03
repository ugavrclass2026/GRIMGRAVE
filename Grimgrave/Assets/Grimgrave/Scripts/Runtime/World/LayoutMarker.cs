using Grimgrave.Visuals;
using UnityEngine;

namespace Grimgrave.World
{
    public enum MarkerKind
    {
        Ruin,
        TrooperSpawn,
        Armory,
        CommanderSeat
    }

    /// <summary>
    /// An invisible gameplay position in the Game scene. In the editor it draws a ghost of what will appear there
    /// at runtime, with an arrow for the direction it faces.
    /// </summary>
    public sealed class LayoutMarker : MonoBehaviour
    {
        [SerializeField] private MarkerKind kind;
        [SerializeField] private int index;

        public MarkerKind Kind => kind;

        public static LayoutMarker Create(Transform parent, string name, MarkerKind kind, Pose pose, int index = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pose.position, pose.rotation);
            var marker = go.AddComponent<LayoutMarker>();
            marker.kind = kind;
            marker.index = index;
            return marker;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Mesh preview;
            Color color;
            switch (kind)
            {
                case MarkerKind.Ruin:
                    preview = ModelLibrary.Ruin(index);
                    color = new Color(0.75f, 0.7f, 0.6f, 0.8f);
                    break;
                case MarkerKind.Armory:
                    preview = ModelLibrary.WeaponRack();
                    color = new Color(0.9f, 0.7f, 0.35f, 0.8f);
                    break;
                default:
                    preview = ModelLibrary.TrooperPawn();
                    color = new Color(1f, 0.85f, 0.45f, 0.8f);
                    break;
            }

            Gizmos.color = color;
            Gizmos.DrawMesh(preview, transform.position, transform.rotation, kind == MarkerKind.CommanderSeat ? Vector3.one * 0.6f : Vector3.one);
            Gizmos.color = Color.yellow;
            Vector3 start = transform.position + Vector3.up * 0.2f;
            Vector3 end = start + transform.forward * 1.5f;
            Gizmos.DrawLine(start, end);
            Gizmos.DrawLine(end, end - transform.forward * 0.4f + transform.right * 0.25f);
            Gizmos.DrawLine(end, end - transform.forward * 0.4f - transform.right * 0.25f);
        }
#endif
    }
}
