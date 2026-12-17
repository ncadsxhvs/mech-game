using UnityEngine;
using UnityEngine.Rendering;

namespace Mech.EditorTools
{
    /// <summary>Colours and head ornament that make one mech skin.</summary>
    public sealed class MechSkin
    {
        public enum Crest
        {
            /// <summary>One swept-back fin on top of the helmet.</summary>
            Fin,
            /// <summary>Two horns angled outward.</summary>
            Horns,
        }

        public Material armor;
        public Material trim;
        public Material accent;
        public Material frame;
        public Material visor;
        /// <summary>Glowing colours of the three mech types, the same on every skin.</summary>
        public Material markMelee, markShooter, markSupport;
        public Crest crest;
    }

    /// <summary>
    /// Builds the mech body out of primitives: an original chibi-proportioned armoured robot with a big helmet,
    /// heavy shoulders and shins, a backpack with thruster nozzles, its guns in the right hand and a shield on
    /// the left arm. Joints are empty pivots so <see cref="MechRigAnimator"/> can pose it.
    /// </summary>
    public static class MechRigBuilder
    {
        /// <param name="weaponHand">
        /// The right forearm. The guns are its children "Rifle", "Sniper", "Bazooka" and "Jammer", other carried
        /// weapons go here.
        /// </param>
        /// <remarks>
        /// The chest carries one set of extra parts per mech type, "TypeMark_Melee", "TypeMark_Shooter" and
        /// "TypeMark_Support". Only the set of the mech's current type is meant to be shown.
        /// </remarks>
        public static MechRigAnimator Build(GameObject mech, Transform visual, MechSkin skin, out Transform weaponHand)
        {
            var animator = mech.AddComponent<MechRigAnimator>();

            Transform rig = Pivot("Rig", visual, Vector3.zero);
            Transform hips = Pivot("Hips", rig, new Vector3(0f, 0.66f, 0f));
            Cube("WaistCore", hips, V(0f, 0f, 0f), V(0.36f, 0.18f, 0.26f), skin.frame);
            Cube("SkirtFront", hips, V(0f, -0.04f, 0.16f), V(0.4f, 0.2f, 0.06f), skin.armor);
            Cube("SkirtCrotch", hips, V(0f, -0.03f, 0.19f), V(0.12f, 0.24f, 0.06f), skin.accent);
            Cube("SkirtBack", hips, V(0f, -0.04f, -0.16f), V(0.4f, 0.2f, 0.06f), skin.armor);
            Cube("Skirt_L", hips, V(-0.24f, -0.03f, 0f), V(0.07f, 0.22f, 0.3f), skin.trim);
            Cube("Skirt_R", hips, V(0.24f, -0.03f, 0f), V(0.07f, 0.22f, 0.3f), skin.trim);

            Transform legL = Leg("L", hips, -1f, skin, out Transform kneeL);
            Transform legR = Leg("R", hips, 1f, skin, out Transform kneeR);

            Transform chest = Pivot("Chest", hips, new Vector3(0f, 0.1f, 0f));
            Cube("Abdomen", chest, V(0f, 0.06f, 0f), V(0.3f, 0.14f, 0.24f), skin.frame);
            Cube("Torso", chest, V(0f, 0.28f, 0f), V(0.56f, 0.32f, 0.38f), skin.trim);
            Cube("ChestPlate", chest, V(0f, 0.31f, 0.2f), V(0.3f, 0.2f, 0.06f), skin.armor);
            Cube("Cockpit", chest, V(0f, 0.19f, 0.2f), V(0.18f, 0.1f, 0.07f), skin.accent);
            Cube("Vent_L", chest, V(-0.2f, 0.34f, 0.2f), V(0.1f, 0.1f, 0.05f), skin.accent);
            Cube("Vent_R", chest, V(0.2f, 0.34f, 0.2f), V(0.1f, 0.1f, 0.05f), skin.accent);
            Cube("Collar", chest, V(0f, 0.46f, 0f), V(0.3f, 0.06f, 0.3f), skin.armor);
            Cube("Backpack", chest, V(0f, 0.3f, -0.27f), V(0.4f, 0.34f, 0.18f), skin.armor);
            Cube("BackpackFin", chest, V(0f, 0.5f, -0.3f), V(0.06f, 0.2f, 0.1f), skin.accent);
            Nozzle("Nozzle_L", chest, V(-0.11f, 0.2f, -0.38f), skin.frame);
            Nozzle("Nozzle_R", chest, V(0.11f, 0.2f, -0.38f), skin.frame);

            Transform head = Head(chest, skin);
            Transform armL = Arm("L", chest, -1f, skin, out Transform elbowL);
            Transform armR = Arm("R", chest, 1f, skin, out Transform elbowR);

            // Shield on the outside of the left forearm.
            Cube("Shield", elbowL, V(-0.14f, -0.1f, 0.02f), V(0.05f, 0.52f, 0.36f), skin.trim);
            Cube("ShieldStripe", elbowL, V(-0.17f, -0.1f, 0.02f), V(0.02f, 0.38f, 0.1f), skin.accent);
            Cube("ShieldTip", elbowL, V(-0.14f, -0.4f, 0.02f), V(0.05f, 0.12f, 0.2f), skin.armor);

            // Rifle lies along the right forearm, so raising the arm points it forward.
            Transform rifle = Pivot("Rifle", elbowR, Vector3.zero);
            Cube("RifleBody", rifle, V(0f, -0.36f, 0.07f), V(0.08f, 0.34f, 0.1f), skin.frame);
            Cube("RifleBarrel", rifle, V(0f, -0.64f, 0.07f), V(0.045f, 0.24f, 0.045f), skin.frame);
            Cube("RifleSight", rifle, V(0f, -0.3f, 0.14f), V(0.05f, 0.14f, 0.05f), skin.accent);

            // Sniper: a slim body with a scope and a barrel twice as long as the rifle's.
            Transform sniper = Pivot("Sniper", elbowR, Vector3.zero);
            Cube("SniperBody", sniper, V(0f, -0.34f, 0.07f), V(0.07f, 0.36f, 0.1f), skin.frame);
            Cube("SniperStock", sniper, V(0f, -0.1f, 0.07f), V(0.05f, 0.14f, 0.07f), skin.trim);
            Cube("SniperBarrel", sniper, V(0f, -0.8f, 0.07f), V(0.035f, 0.56f, 0.035f), skin.frame);
            Cube("SniperBrake", sniper, V(0f, -1.1f, 0.07f), V(0.06f, 0.07f, 0.06f), skin.accent);
            Cube("SniperScope", sniper, V(0f, -0.36f, 0.155f), V(0.05f, 0.24f, 0.05f), skin.trim);
            Cube("SniperLens", sniper, V(0f, -0.485f, 0.155f), V(0.04f, 0.02f, 0.04f), skin.visor);

            // Bazooka: a fat tube that reaches back past the elbow, with a flared mouth and the warhead showing.
            Transform bazooka = Pivot("Bazooka", elbowR, Vector3.zero);
            Tube("BazookaTube", bazooka, V(0f, -0.3f, 0.1f), 0.17f, 0.9f, skin.armor);
            Tube("BazookaMouth", bazooka, V(0f, -0.74f, 0.1f), 0.22f, 0.07f, skin.accent);
            Tube("BazookaRear", bazooka, V(0f, 0.14f, 0.1f), 0.21f, 0.06f, skin.frame);
            Tube("BazookaBand", bazooka, V(0f, -0.2f, 0.1f), 0.185f, 0.05f, skin.trim);
            Cube("BazookaGrip", bazooka, V(0f, -0.3f, 0f), V(0.06f, 0.1f, 0.08f), skin.frame);
            Cube("BazookaSight", bazooka, V(0f, -0.45f, 0.21f), V(0.04f, 0.1f, 0.06f), skin.trim);

            // Jammer: a stubby emitter with two prongs around a glowing core.
            Transform jammer = Pivot("Jammer", elbowR, Vector3.zero);
            Cube("JammerBody", jammer, V(0f, -0.36f, 0.07f), V(0.1f, 0.3f, 0.12f), skin.frame);
            Tube("JammerRing", jammer, V(0f, -0.5f, 0.07f), 0.17f, 0.03f, skin.accent);
            Cube("JammerProng_L", jammer, V(-0.04f, -0.64f, 0.07f), V(0.03f, 0.26f, 0.03f), skin.trim);
            Cube("JammerProng_R", jammer, V(0.04f, -0.64f, 0.07f), V(0.03f, 0.26f, 0.03f), skin.trim);
            Cube("JammerCore", jammer, V(0f, -0.58f, 0.07f), V(0.04f, 0.1f, 0.04f), skin.markSupport);

            TypeMarks(chest, skin);

            weaponHand = elbowR;

            animator.rig = rig;
            animator.hips = hips;
            animator.chest = chest;
            animator.head = head;
            animator.legL = legL;
            animator.legR = legR;
            animator.kneeL = kneeL;
            animator.kneeR = kneeR;
            animator.armL = armL;
            animator.armR = armR;
            animator.elbowL = elbowL;
            animator.elbowR = elbowR;
            return animator;
        }

        /// <summary>
        /// What tells the three types apart at a glance. Every type has a gem in its colour on the chest plate
        /// and its own gear on the backpack, which stays put while the arms and the head move: crossed blade
        /// racks for melee, sensor pods and a range finder for the shooter, a radar dish for support.
        /// </summary>
        static void TypeMarks(Transform chest, MechSkin skin)
        {
            Quaternion diamond = Quaternion.Euler(0f, 0f, 45f);

            Transform melee = Pivot("TypeMark_Melee", chest, Vector3.zero);
            Cube("Gem", melee, V(0f, 0.31f, 0.235f), V(0.1f, 0.1f, 0.03f), skin.markMelee, diamond);
            foreach (float sign in new[] { -1f, 1f })
            {
                Quaternion lean = Quaternion.Euler(0f, 0f, -26f * sign);
                Cube("BladeRack", melee, V(0.2f * sign, 0.44f, -0.4f), V(0.08f, 0.62f, 0.07f), skin.frame, lean);
                Cube("BladeEdge", melee, V(0.2f * sign, 0.44f, -0.445f), V(0.04f, 0.56f, 0.03f), skin.markMelee, lean);
            }

            Transform shooter = Pivot("TypeMark_Shooter", chest, Vector3.zero);
            Cube("Gem", shooter, V(0f, 0.31f, 0.235f), V(0.1f, 0.1f, 0.03f), skin.markShooter, diamond);
            foreach (float sign in new[] { -1f, 1f })
            {
                Cube("Pod", shooter, V(0.29f * sign, 0.36f, -0.3f), V(0.14f, 0.3f, 0.2f), skin.trim);
                Cube("PodLens", shooter, V(0.29f * sign, 0.53f, -0.3f), V(0.1f, 0.04f, 0.14f), skin.markShooter);
            }
            Cube("RangeFinder", shooter, V(0.13f, 0.66f, -0.3f), V(0.035f, 0.34f, 0.035f), skin.frame);
            Cube("RangeFinderTip", shooter, V(0.13f, 0.85f, -0.3f), V(0.06f, 0.05f, 0.06f), skin.markShooter);

            Transform support = Pivot("TypeMark_Support", chest, Vector3.zero);
            Cube("Gem", support, V(0f, 0.31f, 0.235f), V(0.1f, 0.1f, 0.03f), skin.markSupport, diamond);
            Cube("DishMast", support, V(0f, 0.62f, -0.32f), V(0.04f, 0.26f, 0.04f), skin.frame);
            Transform dish = Pivot("Dish", support, V(0f, 0.78f, -0.32f));
            dish.localRotation = Quaternion.Euler(-28f, 0f, 0f);
            Tube("DishPlate", dish, V(0f, 0f, 0f), 0.42f, 0.03f, skin.armor);
            Tube("DishRim", dish, V(0f, 0.012f, 0f), 0.3f, 0.03f, skin.markSupport);
            Cube("DishFeed", dish, V(0f, 0.07f, 0f), V(0.03f, 0.12f, 0.03f), skin.frame);

            shooter.gameObject.SetActive(false);
            support.gameObject.SetActive(false);
            melee.gameObject.SetActive(false);
        }

        static Transform Leg(string side, Transform hips, float sign, MechSkin skin, out Transform knee)
        {
            Transform leg = Pivot($"Leg_{side}", hips, new Vector3(0.15f * sign, -0.08f, 0f));
            Cube("Thigh", leg, V(0f, -0.13f, 0f), V(0.17f, 0.26f, 0.2f), skin.frame);

            knee = Pivot($"Knee_{side}", leg, new Vector3(0f, -0.26f, 0f));
            Cube("KneeCap", knee, V(0f, 0.01f, 0.12f), V(0.16f, 0.14f, 0.08f), skin.trim);
            Cube("Shin", knee, V(0f, -0.15f, 0f), V(0.23f, 0.28f, 0.27f), skin.armor);
            Cube("Ankle", knee, V(0f, -0.2f, 0.14f), V(0.14f, 0.1f, 0.06f), skin.accent);
            Cube("Foot", knee, V(0f, -0.29f, 0.07f), V(0.25f, 0.1f, 0.44f), skin.trim);
            return leg;
        }

        static Transform Arm(string side, Transform chest, float sign, MechSkin skin, out Transform elbow)
        {
            Transform arm = Pivot($"Arm_{side}", chest, new Vector3(0.36f * sign, 0.36f, 0f));
            Cube("ShoulderArmor", arm, V(0.08f * sign, 0.02f, 0f), V(0.3f, 0.26f, 0.34f), skin.armor);
            Cube("ShoulderStripe", arm, V(0.08f * sign, 0.16f, 0f), V(0.2f, 0.04f, 0.36f), skin.trim);
            Cube("UpperArm", arm, V(0.06f * sign, -0.2f, 0f), V(0.14f, 0.2f, 0.16f), skin.frame);

            elbow = Pivot($"Elbow_{side}", arm, new Vector3(0.06f * sign, -0.3f, 0f));
            Cube("Forearm", elbow, V(0f, -0.12f, 0f), V(0.18f, 0.24f, 0.2f), skin.armor);
            Cube("Fist", elbow, V(0f, -0.28f, 0f), V(0.14f, 0.1f, 0.16f), skin.frame);
            return arm;
        }

        static Transform Head(Transform chest, MechSkin skin)
        {
            Transform head = Pivot("Head", chest, new Vector3(0f, 0.5f, 0f));
            Cube("Helmet", head, V(0f, 0.2f, 0f), V(0.46f, 0.38f, 0.44f), skin.armor);
            Cube("Face", head, V(0f, 0.15f, 0.2f), V(0.32f, 0.22f, 0.08f), skin.frame);
            Cube("Visor", head, V(0f, 0.2f, 0.235f), V(0.3f, 0.07f, 0.04f), skin.visor);
            Cube("Chin", head, V(0f, 0.04f, 0.2f), V(0.14f, 0.08f, 0.1f), skin.accent);
            Cube("Ear_L", head, V(-0.25f, 0.2f, 0f), V(0.06f, 0.16f, 0.18f), skin.trim);
            Cube("Ear_R", head, V(0.25f, 0.2f, 0f), V(0.06f, 0.16f, 0.18f), skin.trim);
            Cube("Brow", head, V(0f, 0.33f, 0.21f), V(0.34f, 0.06f, 0.08f), skin.trim);

            // Both ornaments are on every helmet, in the order of the Crest enum. A skin shows one of them.
            Transform fin = Pivot("Crest_Fin", head, Vector3.zero);
            Cube("Crest", fin, V(0f, 0.47f, -0.04f), V(0.05f, 0.2f, 0.34f), skin.accent,
                Quaternion.Euler(-18f, 0f, 0f));
            Transform horns = Pivot("Crest_Horns", head, Vector3.zero);
            Cube("Horn_L", horns, V(-0.17f, 0.47f, 0.04f), V(0.06f, 0.28f, 0.07f), skin.accent,
                Quaternion.Euler(-14f, 0f, 24f));
            Cube("Horn_R", horns, V(0.17f, 0.47f, 0.04f), V(0.06f, 0.28f, 0.07f), skin.accent,
                Quaternion.Euler(-14f, 0f, -24f));
            fin.gameObject.SetActive(skin.crest == MechSkin.Crest.Fin);
            horns.gameObject.SetActive(skin.crest == MechSkin.Crest.Horns);

            return head;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static Transform Pivot(string name, Transform parent, Vector3 localPosition)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPosition;
            return pivot;
        }

        static void Cube(string name, Transform parent, Vector3 position, Vector3 size, Material material,
            Quaternion? rotation = null)
        {
            Part(PrimitiveType.Cube, name, parent, position, size, material, rotation ?? Quaternion.identity);
        }

        static void Nozzle(string name, Transform parent, Vector3 position, Material material)
        {
            // Cylinders are two units tall along Y, lay it down so it points backward.
            Part(PrimitiveType.Cylinder, name, parent, position, new Vector3(0.13f, 0.05f, 0.13f), material,
                Quaternion.Euler(90f, 0f, 0f));
        }

        /// <summary>A cylinder standing along the parent's Y axis.</summary>
        static void Tube(string name, Transform parent, Vector3 position, float diameter, float length,
            Material material)
        {
            // Cylinders are two units tall.
            Part(PrimitiveType.Cylinder, name, parent, position, new Vector3(diameter, length * 0.5f, diameter),
                material, Quaternion.identity);
        }

        static void Part(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 size,
            Material material, Quaternion rotation)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = rotation;
            part.transform.localScale = size;
            Object.DestroyImmediate(part.GetComponent<Collider>());

            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            if (material.shader.name.EndsWith("/Unlit")) renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
