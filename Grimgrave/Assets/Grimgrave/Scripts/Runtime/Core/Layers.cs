using UnityEngine;

namespace Grimgrave.Core
{
    /// <summary>
    /// Physics/render layers. The project setup tool registers these names in the tag manager.
    /// </summary>
    public static class Layers
    {
        /// <summary>Everything that exists on the battlefield. Only the trooper's camera renders it.</summary>
        public const int Field = 8;
        /// <summary>The strategy room and tabletop map. Only the commander's camera renders it.</summary>
        public const int Commander = 9;
        /// <summary>World-space menus.</summary>
        public const int UI = 10;
        /// <summary>Pointer-selectable map pieces and the map surface.</summary>
        public const int Interactable = 11;

        public static readonly string[] Names = { "Field", "Commander", "UI", "Interactable" };
        public static readonly int[] Indices = { Field, Commander, UI, Interactable };

        public static int PointerMask => (1 << UI) | (1 << Interactable);

        public static void SetRecursively(GameObject root, int layer)
        {
            root.layer = layer;
            foreach (Transform child in root.transform)
                SetRecursively(child.gameObject, layer);
        }
    }
}
