using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Visuals;
using Grimgrave.XR;
using UnityEngine;

namespace Grimgrave.Trooper.Weapons
{
    /// <summary>
    /// A weapon held by the player trooper. Each weapon reads the controllers directly; the base class wires
    /// up the hands, the model and damage scaling.
    /// </summary>
    public abstract class Weapon : MonoBehaviour
    {
        protected HandRig Hand { get; private set; }
        protected HandRig OffHand { get; private set; }
        protected WeaponDefinition Definition { get; private set; }
        protected TrooperUnit Trooper => Game.Trooper;
        protected GameObject Model { get; private set; }

        /// <summary>Damage after barrack upgrades.</summary>
        protected float Damage => Definition.damage * Trooper.DamageMultiplier;

        /// <summary>Whether the model hangs off the grip pose (held) or the aim pose (pointed).</summary>
        protected virtual bool MountOnAim => false;

        public static Weapon Create(WeaponType type, HandRig hand, HandRig offHand)
        {
            var go = new GameObject(type.ToString());
            Weapon weapon;
            switch (type)
            {
                case WeaponType.Sword: weapon = go.AddComponent<SwordWeapon>(); break;
                case WeaponType.Bow: weapon = go.AddComponent<BowWeapon>(); break;
                case WeaponType.Flamethrower: weapon = go.AddComponent<FlamethrowerWeapon>(); break;
                case WeaponType.Crossbow: weapon = go.AddComponent<CrossbowWeapon>(); break;
                default: weapon = go.AddComponent<ThrowableWeapon>(); break;
            }
            weapon.Hand = hand;
            weapon.OffHand = offHand;
            weapon.Definition = Game.Database.Get(type);
            go.transform.SetParent(weapon.MountOnAim ? hand.Aim : hand.Grip, false);
            weapon.Model = VisualFactory.CreateMesh("Model", ModelLibrary.Weapon(type), go.transform);
            weapon.OnCreated();
            return weapon;
        }

        protected virtual void OnCreated() { }

        /// <summary>
        /// Called each time the weapon is drawn into the hand. Weapons are built once and kept, so swapping is
        /// only a show and hide: building one mid-fight caused a hitch that broke up the audio.
        /// </summary>
        public virtual void OnDrawn() { }

        /// <summary>Called every frame while the weapon is usable (not paused, dead or in a menu).</summary>
        public abstract void Tick(float deltaTime);

        /// <summary>Called when the weapon must stop whatever it is doing (menu opened, death).</summary>
        public virtual void Suspend() { }

        protected static void Strike(IHittable target, float amount, DamageType type, Vector3 point)
        {
            target.TakeDamage(new DamageInfo(amount, type, DamageSource.Trooper, point));
        }
    }
}
