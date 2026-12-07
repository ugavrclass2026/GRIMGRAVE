using System;
using System.Collections.Generic;
using Grimgrave.Core;
using Grimgrave.UI;
using Grimgrave.Visuals;
using TMPro;
using UnityEngine;

namespace Grimgrave.Trooper
{
    /// <summary>
    /// A rack of weapons at the central tower or a barrack. Weapons whose tower stands can be grabbed with the
    /// weapon hand's grip; locked ones are shown as dark silhouettes.
    /// </summary>
    public sealed class WeaponRack : MonoBehaviour
    {
        private const float GrabRadius = 0.3f;
        private static readonly WeaponType[] Order =
            { WeaponType.Sword, WeaponType.Bow, WeaponType.TarBomb, WeaponType.Flamethrower, WeaponType.HolyWater, WeaponType.Crossbow };

        private sealed class Slot
        {
            public WeaponType Type;
            public Transform Anchor;
            public GameObject Lit;
            public GameObject Locked;
            public TextMeshPro Label;
        }

        private readonly List<Slot> slots = new List<Slot>();

        public static WeaponRack Create(Transform parent, Vector3 position, Quaternion rotation)
        {
            var go = new GameObject("Weapon Rack") { layer = Layers.Field };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var rack = go.AddComponent<WeaponRack>();
            rack.Build();
            return rack;
        }

        private void Build()
        {
            VisualFactory.CreateMesh("Rack", ModelLibrary.WeaponRack(), transform, null, Layers.Field);
            var title = UIFactory.Text(transform, "ARSENAL", 0.09f, Palette.UIAccent, new Vector3(0, 1.62f, 0), 2f, TextAlignmentOptions.Center, Layers.Field);
            title.transform.localRotation = Quaternion.Euler(0, 180f, 0);

            var locked = VisualFactory.Opaque(new Color(0.07f, 0.07f, 0.08f));
            for (int i = 0; i < Order.Length; i++)
            {
                var type = Order[i];
                var anchor = VisualFactory.CreateEmpty(type.ToString(), transform, Layers.Field).transform;
                // The rack is read from its +Z side, so slots run right-to-left in local space.
                anchor.localPosition = new Vector3(0.8f - i * 0.32f, 0.95f, 0.12f);
                anchor.localRotation = SlotRotation(type);
                var lit = VisualFactory.CreateMesh("Lit", ModelLibrary.Weapon(type), anchor, null, Layers.Field);
                var dark = VisualFactory.CreateMesh("Locked", ModelLibrary.Weapon(type), anchor, locked, Layers.Field);
                var label = UIFactory.Text(transform, Game.Database.Get(type).displayName, 0.045f, Palette.UIText,
                    new Vector3(anchor.localPosition.x, 0.32f, 0.2f), 0.32f, TextAlignmentOptions.Center, Layers.Field);
                label.transform.localRotation = Quaternion.Euler(0, 180f, 0);
                UIFactory.FitInto(label, new Vector2(0.3f, 0.06f));
                label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                slots.Add(new Slot { Type = type, Anchor = anchor, Lit = lit, Locked = dark, Label = label });
            }
        }

        private static Quaternion SlotRotation(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.Sword: return Quaternion.Euler(-90f, 0, 0) * Quaternion.Euler(0, 0, 90f);
                case WeaponType.Bow: return Quaternion.Euler(0, 90f, 0);
                case WeaponType.Flamethrower:
                case WeaponType.Crossbow: return Quaternion.Euler(-70f, 180f, 0);
                default: return Quaternion.identity;
            }
        }

        private void Update()
        {
            var arsenal = Game.Trooper?.Arsenal;
            if (arsenal == null) return;
            foreach (var slot in slots)
            {
                bool carried = arsenal.IsCarried(slot.Type);
                bool available = Game.Towers.IsWeaponAvailable(slot.Type);
                slot.Lit.SetActive(!carried && available);
                slot.Locked.SetActive(!carried && !available);
                slot.Label.color = available && !carried ? Palette.UIText : Palette.UITextDim;
            }
        }

        /// <summary>Returns the takeable weapon nearest <paramref name="handPosition"/>, if any is in reach.</summary>
        public WeaponType? FindGrabbable(Vector3 handPosition, TrooperArsenal arsenal)
        {
            WeaponType? best = null;
            float bestDistance = GrabRadius;
            foreach (var slot in slots)
            {
                if (!arsenal.CanTake(slot.Type)) continue;
                float distance = Vector3.Distance(slot.Anchor.position, handPosition);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = slot.Type;
                }
            }
            return best;
        }

        public static IEnumerable<WeaponType> AllWeapons => Order;
    }
}
