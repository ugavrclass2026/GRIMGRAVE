using System.Collections.Generic;
using UnityEngine;

namespace Grimgrave.Core
{
    /// <summary>
    /// Root asset that references every definition the game needs at runtime.
    /// </summary>
    [CreateAssetMenu(menuName = "Grimgrave/Game Database")]
    public sealed class GameDatabase : ScriptableObject
    {
        public BalanceSettings balance;
        public VisualAssets visuals;
        public List<EnemyDefinition> enemies = new List<EnemyDefinition>();
        public List<TowerDefinition> towers = new List<TowerDefinition>();
        public List<WeaponDefinition> weapons = new List<WeaponDefinition>();

        private Dictionary<EnemyType, EnemyDefinition> enemyLookup;
        private Dictionary<TowerType, TowerDefinition> towerLookup;
        private Dictionary<WeaponType, WeaponDefinition> weaponLookup;

        public EnemyDefinition Get(EnemyType type) => Lookup(ref enemyLookup, enemies, e => e.type)[type];
        public TowerDefinition Get(TowerType type) => Lookup(ref towerLookup, towers, t => t.type)[type];
        public WeaponDefinition Get(WeaponType type) => Lookup(ref weaponLookup, weapons, w => w.type)[type];

        /// <summary>The tower whose construction unlocks a weapon, or null for weapons no tower grants.</summary>
        public TowerDefinition TowerGranting(WeaponType weapon)
        {
            foreach (var tower in towers)
                if (tower.grantsWeapon && tower.weapon == weapon)
                    return tower;
            return null;
        }

        private static Dictionary<TKey, TDef> Lookup<TKey, TDef>(
            ref Dictionary<TKey, TDef> cache, List<TDef> source, System.Func<TDef, TKey> key)
        {
            if (cache != null) return cache;
            cache = new Dictionary<TKey, TDef>();
            foreach (var def in source)
                cache[key(def)] = def;
            return cache;
        }

        private void OnValidate()
        {
            enemyLookup = null;
            towerLookup = null;
            weaponLookup = null;
        }
    }
}
