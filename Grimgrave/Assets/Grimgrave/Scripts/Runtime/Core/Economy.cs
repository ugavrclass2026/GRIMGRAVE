using System;
using UnityEngine;

namespace Grimgrave.Core
{
    /// <summary>
    /// Shared gold purse. Gold trickles in passively and from mines and events.
    /// </summary>
    public sealed class Economy : MonoBehaviour
    {
        private float gold;

        public int Gold => Mathf.FloorToInt(gold);
        public float IncomePerSecond => Game.Balance.passiveGoldPerSecond + Game.Towers.GoldIncomeBonus;

        /// <summary>Raised whenever the whole-number gold amount changes.</summary>
        public event Action<int> GoldChanged;
        /// <summary>Raised for lump-sum gains (chests, refunds) so they can be celebrated.</summary>
        public event Action<int> BonusReceived;

        private void Start()
        {
            gold = Game.Balance.startingGold;
            GoldChanged?.Invoke(Gold);
        }

        private void Update()
        {
            if (!Game.IsRunning) return;
            int before = Gold;
            gold += IncomePerSecond * Time.deltaTime;
            if (Gold != before) GoldChanged?.Invoke(Gold);
        }

        public bool CanAfford(int cost) => Gold >= cost;

        public bool TrySpend(int cost)
        {
            if (!CanAfford(cost)) return false;
            gold -= cost;
            GoldChanged?.Invoke(Gold);
            return true;
        }

        public void Add(int amount)
        {
            if (amount <= 0) return;
            gold += amount;
            GoldChanged?.Invoke(Gold);
            BonusReceived?.Invoke(amount);
        }
    }
}
