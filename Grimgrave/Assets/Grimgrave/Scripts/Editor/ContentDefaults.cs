using Grimgrave.Core;

namespace Grimgrave.EditorTools
{
    /// <summary>
    /// Starting values for every definition asset. The setup tool writes these once; afterwards the assets
    /// themselves are the source of truth and can be tuned in the inspector.
    /// Scale used to translate the design's words into numbers:
    /// speed m/s (very low 0.7, low 1.1, medium 1.5, high 2.8, very high 4),
    /// health (very low 15, low 40, medium 80, high 280, very high 1200),
    /// armor (none 0, very low 0.1, low 0.2, medium 0.35, very high 0.6),
    /// tower cost (very low 50, medium 100, high 150, very high 250).
    /// </summary>
    public static class ContentDefaults
    {
        public static void Apply(EnemyDefinition d)
        {
            switch (d.type)
            {
                case EnemyType.Shambler:
                    Set(d, "Shambler", 1.5f, 60f, 4f, 1.5f, 8, 1, 0.1f, EnemyBehaviour.SeekCore, 0.35f, 1.8f, 10);
                    break;
                case EnemyType.GigaShambler:
                    Set(d, "Giga Shambler", 0.7f, 1200f, 40f, 2.0f, 1, 8, 0.2f, EnemyBehaviour.Juggernaut, 0.9f, 4f, 120);
                    d.breaksWalls = false;
                    d.attackRange = 1.4f;
                    break;
                case EnemyType.Wraith:
                    Set(d, "Wraith", 2.8f, 40f, 6f, 1.0f, 5, 2, 0f, EnemyBehaviour.SeekCore, 0.35f, 1.9f, 15);
                    d.flying = true;
                    d.hoverHeight = 0.5f;
                    break;
                case EnemyType.Hollow:
                    Set(d, "Hollow", 1.1f, 280f, 25f, 1.6f, 3, 5, 0.6f, EnemyBehaviour.SeekCore, 0.4f, 2.0f, 50);
                    break;
                case EnemyType.Spider:
                    Set(d, "Spider", 4f, 15f, 2f, 1.0f, 12, 3, 0f, EnemyBehaviour.HuntTrooper, 0.3f, 0.6f, 6);
                    d.attackRange = 0.6f;
                    break;
                case EnemyType.Gargoyle:
                    Set(d, "Gargoyle", 1.1f, 280f, 25f, 1.8f, 1, 3, 0.35f, EnemyBehaviour.HuntTowers, 0.6f, 1.6f, 45);
                    d.flying = true;
                    d.hoverHeight = 4f;
                    break;
            }
        }

        private static void Set(EnemyDefinition d, string name, float speed, float health, float damage, float interval,
            int group, int difficulty, float armor, EnemyBehaviour behaviour, float radius, float height, int score)
        {
            d.displayName = name;
            d.speed = speed;
            d.health = health;
            d.damage = damage;
            d.attackInterval = interval;
            d.groupSize = group;
            d.difficulty = difficulty;
            d.armor = armor;
            d.behaviour = behaviour;
            d.bodyRadius = radius;
            d.bodyHeight = height;
            d.scoreValue = score;
        }

        public static void Apply(TowerDefinition t)
        {
            switch (t.type)
            {
                case TowerType.ArcherOutpost:
                    Set(t, "Archer Outpost", "Looses arrows at the nearest threat to the chapel from a long way off.",
                        50, 18f, 14f, 1.2f, 1.6f, WeaponType.Bow);
                    Upgrades(t, "Fire Arrows", "Arrows burn for extra fire damage that ignores armor.",
                        "Poison Arrows", "Arrows sap 2% of the target's maximum health.");
                    break;
                case TowerType.WallOutpost:
                    Set(t, "Wall Outpost", "Raises walls to other wall outposts in range. Walls share damage and take 40% less.",
                        50, 13f, 0f, 0f, 1.3f, WeaponType.Sword);
                    Upgrades(t, "Larger Walls", "Reaches further to link with other outposts.",
                        "Stronger Walls", "Walls take a further 20% less damage.");
                    break;
                case TowerType.TarFlinger:
                    Set(t, "Tar Flinger", "Hurls tar that slows ground enemies. Tarred foes take triple damage from their next fire.",
                        150, 9f, 0f, 1.5f, 1.7f, WeaponType.TarBomb);
                    Upgrades(t, "Stickier Tar", "Tar slows enemies far more.",
                        "Large Nozzle", "Throws faster and further.");
                    break;
                case TowerType.Scorcher:
                    Set(t, "Scorcher", "Breathes fire over groups of nearby enemies.",
                        100, 5.5f, 18f, 0.8f, 1.5f, WeaponType.Flamethrower);
                    Upgrades(t, "Bigger Spray", "Longer reach and burns more enemies at once.",
                        "Sticky Fire", "Leaves enemies burning for three seconds.");
                    break;
                case TowerType.GoldMine:
                    Set(t, "Gold Mine", "Digs up gold, adding to your income.", 100, 0f, 0f, 0f, 1.8f, null);
                    Upgrades(t, "Better Mining", "Digs up even more gold.",
                        "War Mine", "Mines iron instead of gold: all damage-dealing towers hit harder.");
                    break;
                case TowerType.Barrack:
                    Set(t, "Barrack", "Another place for the trooper to change weapons.", 50, 0f, 0f, 0f, 1.9f, null);
                    Upgrades(t, "Sharper Weapons", "The trooper's weapons deal more damage.",
                        "Bigger Pockets", "The trooper can carry one more weapon.");
                    break;
                case TowerType.HolyFountain:
                    Set(t, "Holy Fountain", "Constantly sears every enemy within its wide radius.",
                        150, 12f, 3f, 4f, 1.8f, WeaponType.HolyWater);
                    Upgrades(t, "Soothing Aura", "Heals the trooper and speeds their teleport within range.",
                        "Cleansing Aura", "Strips armor from every enemy within range.");
                    break;
                case TowerType.Executor:
                    Set(t, "Executor", "Fires enormous stakes at the toughest enemy in range.",
                        250, 10f, 150f, 0.25f, 1.8f, WeaponType.Crossbow);
                    Upgrades(t, "Finisher", "Fires half as often, but every stake kills outright.",
                        "Piercer", "Less damage, but stakes pass through up to two more enemies.");
                    break;
            }
        }

        private static void Set(TowerDefinition t, string name, string description, int cost, float range, float damage,
            float rate, float footprint, WeaponType? weapon)
        {
            t.displayName = name;
            t.description = description;
            t.cost = cost;
            t.range = range;
            t.damage = damage;
            t.attacksPerSecond = rate;
            t.maxHealth = 300f;
            t.footprintRadius = footprint;
            t.buildTime = 6f;
            t.grantsWeapon = weapon.HasValue;
            t.weapon = weapon ?? WeaponType.Sword;
        }

        private static void Upgrades(TowerDefinition t, string aName, string aDescription, string bName, string bDescription)
        {
            t.upgradeA = new UpgradeDefinition { displayName = aName, description = aDescription };
            t.upgradeB = new UpgradeDefinition { displayName = bName, description = bDescription };
        }

        public static void Apply(WeaponDefinition w)
        {
            switch (w.type)
            {
                case WeaponType.Sword:
                    Set(w, "Sword", "Swing it at enemies.", 30f, 0.45f, 1f, 0f, 2f, 35f);
                    break;
                case WeaponType.Bow:
                    Set(w, "Bow", "Pinch the string with your other trigger, draw back and let go.", 18f, 0.3f, 0f, 48f, 15f, 15f);
                    break;
                case WeaponType.TarBomb:
                    Set(w, "Tar Bomb", "Hold the trigger to draw a bomb, throw it and let go.", 0f, 3f, 2.5f, 0f, 8f, 3f);
                    break;
                case WeaponType.Flamethrower:
                    Set(w, "Flamethrower", "Hold the trigger to spray fire.", 18f, 0f, 5f, 0f, 5f, 18f);
                    break;
                case WeaponType.HolyWater:
                    Set(w, "Holy Water", "Throw at enemies, or at your own feet to heal and recharge your teleport.", 15f, 5f, 2.5f, 0f, 8f, 6f);
                    break;
                case WeaponType.Crossbow:
                    Set(w, "Crossbow", "Point and pull the trigger. Reloads itself in ten seconds.", 90f, 10f, 0f, 60f, 20f, 9f);
                    break;
            }
        }

        private static void Set(WeaponDefinition w, string name, string description, float damage, float cooldown,
            float range, float speed, float aiRange, float aiDps)
        {
            w.displayName = name;
            w.description = description;
            w.damage = damage;
            w.cooldown = cooldown;
            w.range = range;
            w.projectileSpeed = speed;
            w.aiRange = aiRange;
            w.aiDamagePerSecond = aiDps;
        }
    }
}
