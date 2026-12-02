using UnityEngine;

namespace Grimgrave.Core
{
    public enum WeaponType
    {
        Sword,
        Bow,
        TarBomb,
        Flamethrower,
        HolyWater,
        Crossbow
    }

    [CreateAssetMenu(menuName = "Grimgrave/Weapon Definition")]
    public sealed class WeaponDefinition : ScriptableObject
    {
        public WeaponType type;
        public string displayName;
        [TextArea] public string description;

        public float damage = 10f;
        [Tooltip("Seconds before the weapon can be used again (reload, new bomb, hit cooldown).")]
        public float cooldown = 0.5f;
        [Tooltip("Reach, cone length or splash radius depending on the weapon.")]
        public float range = 2f;
        [Tooltip("Projectile launch speed when relevant.")]
        public float projectileSpeed = 30f;

        [Header("AI trooper approximation")]
        public float aiRange = 2f;
        public float aiDamagePerSecond = 20f;
    }
}
