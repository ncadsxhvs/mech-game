using System.Linq;
using UnityEngine;

namespace Mech.EditorTools
{
    /// <summary>
    /// The four characters' own weapons, see <see cref="MechCharacters.SignatureOf"/>: Vanguard's shotgun,
    /// Nocturne's missile pod, Seraph's heal gun and Reaper's scythe. Each one sets its character's way of
    /// fighting apart from the others. Their models are part of the mech model, from Art/Mech/build_mech.py.
    /// </summary>
    public static partial class MechPrototypeSceneBuilder
    {
        /// <summary>The shots of the signature weapons, shared by every mech.</summary>
        sealed class SignatureAssets
        {
            public Projectile pellet, missile, healShot;
        }

        static SignatureAssets s_signature;

        /// <summary>Makes the shots of the signature weapons, once per build.</summary>
        static void BuildSignatureAssets(Materials materials)
        {
            var a = new SignatureAssets();
            Material pelletBolt = Materials.Create("PelletShot", UnlitShader, new Color(2.2f, 1.2f, 0.4f));
            a.pellet = BuildProjectilePrefab("PelletShot", pelletBolt,
                BuildImpactPrefab("PelletImpact", pelletBolt, 0.08f, 0.35f, 0.12f, Sound("Hit_Shot"), 0.3f));
            a.pellet.radius = 0.1f;

            Material healBolt = Materials.Create("HealShot", UnlitShader, new Color(0.6f, 2.4f, 1.3f));
            a.healShot = BuildProjectilePrefab("HealShot", healBolt,
                BuildImpactPrefab("HealImpact", healBolt, 0.2f, 0.9f, 0.2f));

            a.missile = BuildMissilePrefab(materials,
                BuildExplosionPrefab("ExplosionMissile", materials, 1.2f, 0.6f, 6, 0.15f, Sound("Explosion_Small")));
            s_signature = a;
        }

        /// <summary>A small rocket with a bright head, smaller and quicker to turn than the bazooka's.</summary>
        static Projectile BuildMissilePrefab(Materials materials, GameObject explosion)
        {
            var root = new GameObject("Missile");
            GameObject body = Visual(PrimitiveType.Cylinder, "Body", root.transform, materials.rocketBody);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.1f, 0.16f, 0.1f);
            GameObject head = Visual(PrimitiveType.Sphere, "Head", root.transform, materials.rocketFlame);
            head.transform.localPosition = new Vector3(0f, 0f, 0.17f);
            head.transform.localScale = new Vector3(0.1f, 0.1f, 0.16f);
            GameObject flame = Visual(PrimitiveType.Sphere, "Flame", root.transform, materials.rocketFlame);
            flame.transform.localPosition = new Vector3(0f, 0f, -0.24f);
            flame.transform.localScale = new Vector3(0.08f, 0.08f, 0.24f);
            AddTrail(root, materials.rocketFlame, 0.25f, 0.12f);
            MechEffectsBuilder.AddRocketSmoke(flame.transform);

            var projectile = root.AddComponent<Projectile>();
            projectile.radius = 0.15f;
            projectile.impactEffect = explosion;
            return SaveAsPrefab(root, root.name).GetComponent<Projectile>();
        }

        /// <param name="weaponHand">The right forearm, which holds the guns. They point down it, along -Y.</param>
        /// <param name="hand">The right hand, which holds the scythe. Its shaft points along +Z.</param>
        static WeaponSlot[] BuildSignatureWeapons(Transform weaponHand, Transform hand)
        {
            SignatureAssets a = s_signature;
            return new[] { Shotgun(weaponHand, a), MissilePod(weaponHand, a), HealGun(weaponHand, a), Scythe(hand, a) };
        }

        /// <summary>
        /// Vanguard's shotgun: eight pellets a shot, deadly up close and falling apart past twenty metres. It
        /// makes Vanguard the one who walks into a fight rather than holding back.
        /// </summary>
        static WeaponSlot Shotgun(Transform weaponHand, SignatureAssets a)
        {
            GameObject gun = weaponHand.Find("Shotgun").gameObject;

            return new WeaponSlot
            {
                id = "gun.shotgun",
                name = "Breaker shotgun",
                description = "Eight pellets a shot that shred anything close and spread out past twenty metres.",
                kind = WeaponKind.Gun,
                color = new Color(1f, 0.6f, 0.25f),
                carried = gun,
                projectilePrefab = a.pellet,
                fireSound = Sound("Shot_Shotgun"),
                automatic = false,
                fireInterval = 0.7f,
                magazineSize = 6,
                reloadTime = 2.2f,
                shotDamage = 6f,
                shotKnockback = 1.2f,
                projectileSpeed = 120f,
                shotRange = 30f,
                shotHomingTurnRate = 0f,
                aimSpreadDegrees = 5f,
                pellets = 8,
                recoilShake = 0.3f,
            };
        }

        /// <summary>
        /// Nocturne's missile pod: four small missiles a shot that fan out and turn hard onto a locked target.
        /// Nocturne picks targets from cover and lets the missiles find them.
        /// </summary>
        static WeaponSlot MissilePod(Transform weaponHand, SignatureAssets a)
        {
            GameObject gun = weaponHand.Find("MissilePod").gameObject;

            return new WeaponSlot
            {
                id = "gun.missiles",
                name = "Swarm pod",
                description = "Four small missiles a shot that fan out and turn hard onto a locked target.",
                kind = WeaponKind.Gun,
                color = new Color(1f, 0.35f, 0.4f),
                carried = gun,
                projectilePrefab = a.missile,
                fireSound = Sound("Shot_Missiles"),
                automatic = false,
                fireInterval = 1f,
                magazineSize = 3,
                reloadTime = 2.8f,
                shotDamage = 11f,
                shotKnockback = 3f,
                projectileSpeed = 46f,
                shotRange = 100f,
                shotHomingTurnRate = 200f,
                aimSpreadDegrees = 22f,
                pellets = 4,
                recoilShake = 0.15f,
            };
        }

        /// <summary>
        /// Seraph's heal gun: a stream of green bolts that repair the team mate they hit, and only sting an
        /// enemy. While it is in hand, locking on picks team mates.
        /// </summary>
        static WeaponSlot HealGun(Transform weaponHand, SignatureAssets a)
        {
            GameObject gun = weaponHand.Find("HealGun").gameObject;

            return new WeaponSlot
            {
                id = "gun.heal",
                name = "Mender",
                description = "A stream of bolts that repair the team mate they hit and only sting an enemy.",
                kind = WeaponKind.Gun,
                color = new Color(0.45f, 1f, 0.7f),
                carried = gun,
                projectilePrefab = a.healShot,
                fireSound = Sound("Shot_Heal"),
                automatic = true,
                fireInterval = 0.15f,
                magazineSize = 30,
                reloadTime = 2f,
                shotDamage = 2f,
                shotKnockback = 0f,
                projectileSpeed = 90f,
                shotRange = 50f,
                shotHomingTurnRate = 180f,
                heal = 5f,
            };
        }

        /// <summary>Length of the scythe's shaft past the hand, to the blade, as Art/Mech/build_mech.py makes it.</summary>
        const float ScytheShaft = 2.6f;

        /// <summary>
        /// Reaper's scythe: a long shaft with a hooked blade at the end, swung in wide sweeps round the mech.
        /// Every hit gives Reaper back part of the armour it took, so Reaper lives by staying in the crowd.
        /// </summary>
        static WeaponSlot Scythe(Transform hand, SignatureAssets a)
        {
            GameObject scythe = hand.Find("Scythe").gameObject;
            // Reaper's back carries the same scythe, put away while this one is in the hand.
            Transform back = hand.root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == "Stowed_Scythe");

            return new WeaponSlot
            {
                id = "sword.scythe",
                name = "Reaper's scythe",
                description = "A long scythe swung in wide sweeps round the mech, drinking armour from what it cuts.",
                kind = WeaponKind.Sword,
                color = new Color(0.55f, 1f, 0.7f),
                carried = scythe,
                stowed = back != null ? back.gameObject : null,
                reach = 5.5f,
                lungeStopDistance = 3.6f,
                bladeLength = ScytheShaft + 0.2f,
                arcDegrees = 130f,
                damageScale = 1.1f,
                wideSweeps = true,
                lifeSteal = 0.3f,
            };
        }
    }
}
