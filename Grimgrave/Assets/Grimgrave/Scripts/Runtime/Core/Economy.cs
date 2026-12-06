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

        /// <summary>The unrounded purse, sent to the online Commander.</summary>
        public float ExactGold => gold;

        private void Update()
        {
            if (!Game.IsRunning || Game.Manager.WaitingForBoard || Net.NetSession.IsReplica) return;
            int before = Gold;
            gold += IncomePerSecond * Time.deltaTime;
            if (Gold != before) GoldChanged?.Invoke(Gold);
        }

        public bool CanAfford(int cost) => Gold >= cost;

        private float predictedUntil;

        /// <summary>Online Commander only: keeps a just-spent amount until the host has caught up.</summary>
        public void HoldPrediction(float seconds) => predictedUntil = Time.time + seconds;

        /// <summary>Online Commander only: copies the host's purse.</summary>
        public void SetFromNetwork(float amount)
        {
            if (Time.time < predictedUntil) return;
            int before = Gold;
            gold = amount;
            if (Gold != before) GoldChanged?.Invoke(Gold);
        }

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
