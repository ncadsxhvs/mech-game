using UnityEditor;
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
    /// Puts the mech body together: an original chibi-proportioned armoured robot with a big helmet, heavy
    /// shoulders and shins, a backpack with thruster nozzles and a shield on the left arm. The body is the
    /// model made by Art/Mech/build_mech.py, one skinned mesh per paint colour on a skeleton whose joints
    /// <see cref="MechRigAnimator"/> poses. The model holds several bodies on that one skeleton, of which a
    /// mech wears one. The guns and the gear that marks the mech's type are still built here out of
    /// primitives and hang off the joints.
    /// </summary>
    public static class MechRigBuilder
    {
        /// <summary>One body in the model. The names of its meshes start with the prefix.</summary>
        public readonly struct Body
        {
            public readonly string prefix, id, name, description;

            public Body(string prefix, string id, string name, string description)
            {
                this.prefix = prefix;
                this.id = id;
                this.name = name;
                this.description = description;
            }
        }

        /// <summary>Every body in the model. The first is the standard one, whose meshes have no prefix.</summary>
        public static readonly Body[] Bodies =
        {
            new Body(string.Empty, "body.vanguard", "Vanguard",
                "The standard frame. A big rounded helmet, heavy shoulders, a backpack and a shield. It wears the crest of its skin."),
            new Body("Nocturne_", "body.nocturne", "Nocturne",
                "A night knight. A cowl with two tall ears, a scalloped cape and bladed gauntlets."),
            new Body("Seraph_", "body.seraph", "Seraph",
                "An angel. Two feathered wings, a halo behind the helmet and swept shoulders."),
            new Body("Reaper_", "body.reaper", "Reaper",
                "Death itself. A skull in a hood, bare ribs under a ragged cloak and a scythe across the back."),
        };

        /// <param name="weaponHand">
        /// The right forearm. The guns are its children "Rifle", "Sniper", "Bazooka" and "Jammer", other carried
        /// weapons go here.
        /// </param>
        /// <remarks>
        /// The chest carries one set of extra parts per mech type, "TypeMark_Melee", "TypeMark_Shooter" and
        /// "TypeMark_Support". Only the set of the mech's current type is meant to be shown.
        /// </remarks>
        /// <param name="bodies">
        /// One holder per entry of <see cref="Bodies"/>, with that body's meshes in it. Only the first is
        /// switched on. The first also holds the two helmet ornaments, "Crest_Fin" and "Crest_Horns", of which
        /// a skin shows one.
        /// </param>
        public static MechRigAnimator Build(GameObject mech, Transform visual, MechSkin skin, out Transform weaponHand,
            out GameObject[] bodies)
        {
            var animator = mech.AddComponent<MechRigAnimator>();

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(MechModelImport.ModelPath);
            if (asset == null)
                throw new System.IO.FileNotFoundException(
                    "The mech model is missing. Make it by running Art/Mech/build_mech.py with Blender.",
                    MechModelImport.ModelPath);

            // A plain copy rather than a link to the model, so its parts can be regrouped below.
            GameObject model = Object.Instantiate(asset, visual);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            // The joints are posed from code, there is nothing for an Animator to play.
            foreach (Animator unused in model.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(unused);

            static bool Square(Quaternion rotation) => Quaternion.Angle(rotation, Quaternion.identity) < 0.01f;

            Transform Joint(string name)
            {
                Transform joint = FindDeep(model.transform, name);
                if (joint == null) throw new MissingReferenceException($"The mech model has no joint \"{name}\".");
                // The animator sets joint rotations outright, which only works from a square rest pose.
                if (!Square(joint.localRotation) || !Square(Quaternion.Inverse(visual.rotation) * joint.rotation))
                    throw new System.InvalidOperationException($"The joint \"{name}\" of the mech model is not square.");
                return joint;
            }

            // The file format stands the skeleton up with a quarter turn on its holder and the opposite turn
            // on the first joint. The two cancel, so both are taken out.
            Transform root = FindDeep(model.transform, "Rig");
            if (root != null && root.parent != model.transform && Square(root.parent.localRotation * root.localRotation))
            {
                root.parent.localRotation = Quaternion.identity;
                root.localRotation = Quaternion.identity;
            }

            Transform rig = Joint("Rig");
            Transform hips = Joint("Hips");
            Transform chest = Joint("Chest");
            Transform head = Joint("Head");
            Transform legL = Joint("Leg_L"), legR = Joint("Leg_R");
            Transform kneeL = Joint("Knee_L"), kneeR = Joint("Knee_R");
            Transform armL = Joint("Arm_L"), armR = Joint("Arm_R");
            Transform elbowL = Joint("Elbow_L"), elbowR = Joint("Elbow_R");

            // A model that came in mirrored or back to front would still pose, just wrongly.
            if (visual.InverseTransformPoint(armL.position).x >= 0f || visual.InverseTransformPoint(armR.position).x <= 0f)
                throw new System.InvalidOperationException("The mech model has its left and right swapped.");

            // A holder per body. The meshes are moved by the skeleton, not by what they hang under, so they can
            // be grouped freely.
            var holders = new Transform[Bodies.Length];
            for (int i = 0; i < Bodies.Length; i++) holders[i] = Pivot($"Body_{Bodies[i].name}", model.transform, Vector3.zero);

            // Both ornaments are on the standard helmet, in the order of the Crest enum. A skin shows one of them.
            Transform fin = Pivot("Crest_Fin", holders[0], Vector3.zero);
            Transform horns = Pivot("Crest_Horns", holders[0], Vector3.zero);

            // Every mesh is named Part_Colour and wears the one material of that colour.
            SkinnedMeshRenderer[] parts = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (parts.Length == 0) throw new System.InvalidOperationException("The mech model has no skinned meshes.");
            foreach (SkinnedMeshRenderer part in parts)
            {
                string name = part.name;
                string colour = name.Substring(name.LastIndexOf('_') + 1);
                Material material = colour switch
                {
                    "Armor" => skin.armor,
                    "Trim" => skin.trim,
                    "Accent" => skin.accent,
                    "Frame" => skin.frame,
                    "Visor" => skin.visor,
                    _ => throw new System.InvalidOperationException($"The mesh \"{name}\" of the mech model has no known colour."),
                };
                part.sharedMaterial = material;
                if (SignedVolume(part.sharedMesh) <= 0f)
                    throw new System.InvalidOperationException($"The mesh \"{name}\" of the mech model is inside out.");
                if (colour == "Visor" && visual.InverseTransformPoint(part.bounds.center).z <= 0f)
                    throw new System.InvalidOperationException("The mech model faces backward.");
                if (material.shader.name.EndsWith("/Unlit")) part.shadowCastingMode = ShadowCastingMode.Off;
                // A posed limb reaches outside the box the mesh had at rest, and must not be culled for it.
                part.updateWhenOffscreen = true;

                // The standard body's meshes have no prefix, so it takes whatever no other body claims.
                int body = 0;
                for (int i = 1; i < Bodies.Length; i++)
                    if (name.StartsWith(Bodies[i].prefix)) body = i;

                if (name.StartsWith("Crest_Fin_")) part.transform.SetParent(fin, true);
                else if (name.StartsWith("Crest_Horns_")) part.transform.SetParent(horns, true);
                else part.transform.SetParent(holders[body], true);
            }

            bodies = new GameObject[Bodies.Length];
            for (int i = 0; i < Bodies.Length; i++)
            {
                if (holders[i].GetComponentsInChildren<SkinnedMeshRenderer>(true).Length == 0)
                    throw new System.InvalidOperationException($"The mech model has no \"{Bodies[i].name}\" body.");
                bodies[i] = holders[i].gameObject;
                bodies[i].SetActive(i == 0);
            }
            fin.gameObject.SetActive(skin.crest == MechSkin.Crest.Fin);
            horns.gameObject.SetActive(skin.crest == MechSkin.Crest.Horns);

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

        /// <summary>Positive for a closed mesh whose faces look outward, negative when they look inward.</summary>
        static float SignedVolume(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            float sum = 0f;
            for (int i = 0; i < triangles.Length; i += 3)
                sum += Vector3.Dot(vertices[triangles[i]],
                    Vector3.Cross(vertices[triangles[i + 1]], vertices[triangles[i + 2]]));
            return sum / 6f;
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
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
