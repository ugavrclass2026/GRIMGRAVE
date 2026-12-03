using System;
using Grimgrave.UI;
using UnityEngine;

namespace Grimgrave.Commander
{
    /// <summary>The map's surface. Pulling the trigger on an empty spot pings it for the trooper.</summary>
    public sealed class MapSurface : MonoBehaviour, IPointerTarget
    {
        public event Action<Vector3> Pressed;

        public void OnPointerEnter(UIPointer pointer) { }
        public void OnPointerExit(UIPointer pointer) { }
        public void OnPointerDown(UIPointer pointer, Vector3 point) => Pressed?.Invoke(point);
        public void OnPointerDrag(UIPointer pointer, Vector3 point) { }
        public void OnPointerUp(UIPointer pointer) { }
    }
}
