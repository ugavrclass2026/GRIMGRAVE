using System;
using System.Collections.Generic;
using Grimgrave.Core;
using UnityEngine;

namespace Grimgrave.Trooper
{
    /// <summary>
    /// The weapons the trooper is carrying. Weapons are exchanged at a rack (central tower or barrack) and a
    /// rack only offers weapons whose tower currently stands, but anything already carried is kept.
    /// </summary>
    public sealed class TrooperArsenal
    {
        private readonly List<WeaponType> carried = new List<WeaponType> { WeaponType.Sword };
        private int activeIndex;

        public IReadOnlyList<WeaponType> Carried => carried;
        public WeaponType Active => carried[activeIndex];
        public int Capacity => Game.Balance.baseWeaponSlots + Game.Towers.ExtraWeaponSlots;
        /// <summary>The weapon in the holster, if two are carried.</summary>
        public WeaponType? Holstered => carried.Count > 1 ? carried[(activeIndex + 1) % carried.Count] : (WeaponType?)null;

        /// <summary>Seconds until the crossbow is loaded again. It reloads even while not held.</summary>
        public float CrossbowReload { get; private set; }
        public bool CrossbowLoaded => CrossbowReload <= 0f;

        public event Action Changed;

        public bool IsCarried(WeaponType weapon) => carried.Contains(weapon);

        /// <summary>Online Commander only: shows the weapon the host's trooper is holding.</summary>
        public void SetFromNetwork(WeaponType weapon)
        {
            if (carried.Count == 1 && carried[0] == weapon) return;
            carried.Clear();
            carried.Add(weapon);
            activeIndex = 0;
            Changed?.Invoke();
        }

        public bool CanTake(WeaponType weapon) => !IsCarried(weapon) && Game.Towers.IsWeaponAvailable(weapon);

        /// <summary>Takes a weapon from a rack, filling a free slot or replacing the weapon in hand.</summary>
        public bool Take(WeaponType weapon)
        {
            if (!CanTake(weapon)) return false;

            // A lost carry slot is only given up now, at the rack.
            while (carried.Count > Capacity)
            {
                int drop = (activeIndex + 1) % carried.Count;
                carried.RemoveAt(drop);
                if (drop < activeIndex) activeIndex--;
            }

            if (carried.Count < Capacity)
            {
                carried.Add(weapon);
                activeIndex = carried.Count - 1;
            }
            else
            {
                carried[activeIndex] = weapon;
            }
            Changed?.Invoke();
            return true;
        }

        /// <summary>Swaps the weapon in hand with the holstered one.</summary>
        public void SwapHolster()
        {
            if (carried.Count < 2) return;
            activeIndex = (activeIndex + 1) % carried.Count;
            Changed?.Invoke();
        }

        public void FireCrossbow(float reloadSeconds) => CrossbowReload = reloadSeconds;

        public void Tick(float deltaTime)
        {
            if (CrossbowReload > 0f) CrossbowReload = Mathf.Max(0f, CrossbowReload - deltaTime);
        }
    }
}
