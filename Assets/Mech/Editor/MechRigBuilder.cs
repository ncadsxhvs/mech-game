using System.Collections.Generic;
using System.Linq;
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

        /// <summary>The weapons worn on a body, by the start of their meshes' names, and the holder each goes in.</summary>
        static readonly (string mesh, string holder)[] s_Stowed =
        {
            ("Reaper_Scythe_", "Stowed_Scythe"),
            ("Ironclad_Hammer_", "Stowed_Hammer"),
            ("Dirge_Bell_", "Stowed_Bell"),
        };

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
            new Body("Ironclad_", "body.ironclad", "Ironclad",
                "A walking fort. A great helm, a furnace in the chest and a hammer across the back."),
            new Body("Oracle_", "body.oracle", "Oracle",
                "A seer. One great eye under a tall mitre, a lens on the chest and three orbs in a ring behind."),
            new Body("Magus_", "body.magus", "Magus",
                "A battle mage. A peaked cowl, a long robe and a ring of runes behind its back."),
            new Body("Warlock_", "body.warlock", "Warlock",
                "A dark caster. Curled horns, a ragged coat, chains on the chest and a lantern at the hip."),
            new Body("Dirge_", "body.dirge", "Dirge",
                "A grave keeper. A hooded helm, ribs over a furnace and a bell hammer on its back."),
        };

        /// <param name="weaponHand">
        /// The right forearm. The guns are its children "Rifle", "Sniper", "Bazooka", "Jammer", "Shotgun",
        /// "MissilePod", "HealGun", "ShieldGun", "ArcaneStaff", "HexStaff" and "BeamGun". The sword hilts, "Hilt_Long", "Hilt_Short" and "Hilt_Chain",
        /// Reaper's "Scythe", Ironclad's "Hammer" and Dirge's "KnellHammer" are in the fist, under the hand joint of the
        /// animator. Reaper's body holds "Stowed_Scythe", Ironclad's "Stowed_Hammer" and Dirge's "Stowed_Bell", the weapon on its back.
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
        /// <summary>
        /// Box round a body's torso in the mech's space, from the vertices of its meshes standing at rest: what is
        /// between the hips and the head and inside the shoulders. Weapons on the back hang behind it.
        /// </summary>
        public static Bounds Torso(Transform mech, GameObject body, MechRigAnimator rig)
        {
            Vector3 hips = mech.InverseTransformPoint(rig.hips.position);
            Vector3 head = mech.InverseTransformPoint(rig.head.position);
            float shoulders = Mathf.Abs(mech.InverseTransformPoint(rig.armR.position).x -
                                        mech.InverseTransformPoint(rig.armL.position).x) * 0.5f;

            bool any = false;
            var box = new Bounds();
            foreach (SkinnedMeshRenderer part in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // A cape hangs over what is on the back, not under it.
                if (part.sharedMesh == null || IsCape(part)) continue;
                Matrix4x4 toMech = mech.worldToLocalMatrix * part.transform.localToWorldMatrix;
                foreach (Vector3 vertex in part.sharedMesh.vertices)
                {
                    Vector3 point = toMech.MultiplyPoint3x4(vertex);
                    if (point.y < hips.y || point.y > head.y || Mathf.Abs(point.x) > shoulders) continue;
                    if (!any) box = new Bounds(point, Vector3.zero);
                    else box.Encapsulate(point);
                    any = true;
                }
            }

            if (!any) throw new System.InvalidOperationException($"The body \"{body.name}\" has no torso.");
            return box;
        }

        /// <summary>Cloth that swings: skinned to the cape joints, not to the body's own.</summary>
        static bool IsCape(SkinnedMeshRenderer part)
        {
            // Every mesh lists the whole skeleton; what counts is which joints its vertices follow.
            if (part.sharedMesh == null) return false;
            Transform[] bones = part.bones;
            foreach (BoneWeight1 weight in part.sharedMesh.GetAllBoneWeights())
                if (weight.weight > 0f && weight.boneIndex < bones.Length && bones[weight.boneIndex] != null &&
                    bones[weight.boneIndex].name.StartsWith("Cape_"))
                    return true;
            return false;
        }

        /// <summary>
        /// Puts a swinging cape on the mech for the body that has one, Reaper: on the joints its cloth is skinned
        /// to, kept out of the body, the limbs and what the body carries on its back. Nothing for a model without
        /// cape joints.
        /// </summary>
        public static MechCape Cape(GameObject mech, MechRigAnimator rig, GameObject[] bodies)
        {
            const int columns = 5, rows = 4;
            var joints = new Transform[columns * rows];
            for (int c = 0; c < columns; c++)
            for (int r = 0; r < rows; r++)
            {
                joints[c * rows + r] = FindDeep(rig.rig, $"Cape_{c}_{r}");
                if (joints[c * rows + r] == null) return null;
            }

            GameObject wearer = bodies.FirstOrDefault(body =>
                body.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(IsCape));
            if (wearer == null) return null;

            var cape = mech.AddComponent<MechCape>();
            cape.body = wearer;
            cape.chest = rig.chest;
            cape.joints = joints;
            cape.columns = columns;
            cape.rows = rows;

            Transform Bone(string name) =>
                FindDeep(rig.rig, name) ?? throw new MissingReferenceException($"The mech model has no joint \"{name}\".");
            var capsules = new List<(Transform from, Transform to, float radius)>
            {
                (rig.hips, rig.head, 0.21f),
            };
            foreach (string side in new[] { "L", "R" })
            {
                capsules.Add((Bone($"Leg_{side}"), Bone($"Knee_{side}"), 0.09f));
                capsules.Add((Bone($"Knee_{side}"), Bone($"Foot_{side}"), 0.085f));
                capsules.Add((Bone($"Arm_{side}"), Bone($"Elbow_{side}"), 0.09f));
                capsules.Add((Bone($"Elbow_{side}"), Bone($"Hand_{side}"), 0.085f));
            }
            cape.capsuleFrom = capsules.Select(capsule => capsule.from).ToArray();
            cape.capsuleTo = capsules.Select(capsule => capsule.to).ToArray();
            cape.capsuleRadius = capsules.Select(capsule => capsule.radius).ToArray();

            // What the body itself carries on its back goes under the cape too.
            Transform stowed = wearer.transform.Cast<Transform>().FirstOrDefault(child => child.name.StartsWith("Stowed_"));
            if (stowed != null)
            {
                cape.underneath = stowed.gameObject;
                float depth = float.PositiveInfinity;
                foreach (SkinnedMeshRenderer part in stowed.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    Matrix4x4 toChest = rig.chest.worldToLocalMatrix * part.transform.localToWorldMatrix;
                    foreach (Vector3 vertex in part.sharedMesh.vertices)
                        depth = Mathf.Min(depth, toChest.MultiplyPoint3x4(vertex).z);
                }
                cape.underneathDepth = depth;
            }
            return cape;
        }

        /// <summary>
        /// Marks the mouth of a gun that lies along the right forearm: the middle of its parts furthest down the
        /// forearm, past the fist. The mark hangs under the gun, so it follows the arm as it comes up.
        /// </summary>
        public static Transform MuzzleTip(Transform gun, MechRigAnimator rig)
        {
            Vector3 elbow = rig.elbowR.position;
            Vector3 down = (rig.handR.position - elbow).normalized;
            var points = new System.Collections.Generic.List<Vector3>();
            float furthest = float.NegativeInfinity;
            foreach (SkinnedMeshRenderer part in gun.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (part.sharedMesh == null) continue;
                Matrix4x4 toWorld = part.transform.localToWorldMatrix;
                foreach (Vector3 vertex in part.sharedMesh.vertices)
                {
                    Vector3 point = toWorld.MultiplyPoint3x4(vertex);
                    points.Add(point);
                    furthest = Mathf.Max(furthest, Vector3.Dot(point - elbow, down));
                }
            }

            if (points.Count == 0) throw new System.InvalidOperationException($"The gun \"{gun.name}\" has no model.");
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (Vector3 point in points)
            {
                if (Vector3.Dot(point - elbow, down) < furthest - 0.01f) continue;
                sum += point;
                count++;
            }

            Transform tip = new GameObject("MuzzleTip").transform;
            tip.SetParent(gun, false);
            tip.position = sum / count;
            return tip;
        }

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
            Transform handR = Joint("Hand_R");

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

            // The gear every body shares comes with the model too. Each piece gets a holder of its own, which
            // the game switches on while the piece is in use: guns by the right forearm, sword hilts in the right
            // fist, the gear of each mech type on the chest.
            var gear = new Dictionary<string, Transform>();
            foreach (string gun in new[] { "Rifle", "Sniper", "Bazooka", "Jammer", "Shotgun", "MissilePod", "HealGun", "ShieldGun", "ArcaneStaff", "HexStaff", "BeamGun" })
                gear[gun + "_"] = Pivot(gun, elbowR, Vector3.zero);
            gear["HiltLong_"] = Pivot("Hilt_Long", handR, Vector3.zero);
            gear["HiltShort_"] = Pivot("Hilt_Short", handR, Vector3.zero);
            gear["HiltChain_"] = Pivot("Hilt_Chain", handR, Vector3.zero);
            gear["Scythe_"] = Pivot("Scythe", handR, Vector3.zero);
            gear["Hammer_"] = Pivot("Hammer", handR, Vector3.zero);
            gear["Knell_"] = Pivot("KnellHammer", handR, Vector3.zero);
            foreach (string type in new[] { "Melee", "Shooter", "Support" })
                gear[$"Mark{type}_"] = Pivot($"TypeMark_{type}", chest, Vector3.zero);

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
                    "MarkMelee" => skin.markMelee,
                    "MarkShooter" => skin.markShooter,
                    "MarkSupport" => skin.markSupport,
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

                Transform holder = null;
                foreach (KeyValuePair<string, Transform> piece in gear)
                    if (name.StartsWith(piece.Key)) holder = piece.Value;

                // Reaper's scythe and Ironclad's hammer on their backs have holders of their own, put away while
                // the weapon is in the hand.
                foreach ((string mesh, string stowed) in s_Stowed)
                {
                    if (holder != null || !name.StartsWith(mesh)) continue;
                    Transform back = holders[body].Find(stowed);
                    holder = back != null ? back : Pivot(stowed, holders[body], Vector3.zero);
                }

                if (holder != null) part.transform.SetParent(holder, true);
                else if (name.StartsWith("Crest_Fin_")) part.transform.SetParent(fin, true);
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

            foreach (KeyValuePair<string, Transform> piece in gear)
                if (piece.Value.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length == 0)
                    throw new System.InvalidOperationException($"The mech model has no \"{piece.Value.name}\" gear.");

            // The gear of a type is only worn while the mech is that type.
            foreach (string type in new[] { "Melee", "Shooter", "Support" })
                gear[$"Mark{type}_"].gameObject.SetActive(false);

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
            animator.handR = handR;
            return animator;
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

        static Transform Pivot(string name, Transform parent, Vector3 localPosition)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = localPosition;
            return pivot;
        }
    }
}
