using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Carries the weapons a mech is not holding on its back. Each one gets a still copy of the model in the hand,
    /// laid flat against the back: the two longest crossed over the shoulders, the next two upright either side,
    /// the last across the waist. A weapon that has a back model of its own, as Reaper's scythe does, keeps it.
    /// </summary>
    public sealed class MechWeaponRack
    {
        /// <summary>A weapon on the back: the copy, and where each of its parts takes its paint from.</summary>
        sealed class Racked
        {
            public GameObject root;
            public readonly List<(Renderer from, MeshRenderer to)> parts = new List<(Renderer, MeshRenderer)>();
        }

        /// <summary>Gap between the back and the weapons on it, and between two crossed weapons, in metres.</summary>
        const float Gap = 0.03f;

        readonly Dictionary<WeaponSlot, Racked> _racked = new Dictionary<WeaponSlot, Racked>();

        /// <summary>
        /// Takes down every copy and racks the weapons of a loadout. The mech must stand in its rest pose with the
        /// body it wears showing, as it does when a loadout or a body is put on.
        /// </summary>
        /// <param name="mech">The mech's root: the rack is laid out in its space.</param>
        /// <param name="chest">The bone the rack hangs from, so the weapons ride with the torso.</param>
        /// <param name="torso">Box round the torso of the body worn, in the mech's space, see
        /// <see cref="MechBodyEntry.torso"/>.</param>
        public void Build(WeaponSlot[] slots, Transform mech, Transform chest, Bounds torso)
        {
            Clear();
            if (slots == null || mech == null || chest == null) return;

            var items = new List<(WeaponSlot slot, Racked racked, Vector3 size)>();
            foreach (WeaponSlot slot in slots)
            {
                if (slot == null || slot.IsEmpty || slot.carried == null || slot.stowed != null) continue;
                if (_racked.ContainsKey(slot)) continue;
                Racked racked = Copy(slot.carried.transform, out Bounds bounds);
                if (racked == null) continue;
                _racked[slot] = racked;
                items.Add((slot, racked, bounds.size));
            }

            // The longest weapons take the places with the most room.
            items.Sort((a, b) => Longest(b.size).CompareTo(Longest(a.size)));
            // Of the two crossed over the back, the thicker lies against it and the thinner over it, which keeps
            // the pair close to the body.
            if (items.Count > 1 && Thinnest(items[1].size) > Thinnest(items[0].size))
                (items[0], items[1]) = (items[1], items[0]);

            Bounds back = torso;
            float crossDepth = 0f;
            for (int i = 0; i < items.Count && i < Spots.Length; i++)
            {
                (Vector3 place, Vector3 along) = Spots[i](back);
                float thin = Thinnest(items[i].size);
                // Flat against the back, the second crossed weapon over the first.
                float out_ = Gap + thin * 0.5f + (i == 1 ? crossDepth + Gap : 0f);
                if (i == 0) crossDepth = thin;
                place.z = back.min.z - out_;
                Hang(items[i].racked.root.transform, items[i].size, mech, chest, place, along);
            }

            // Past five, a weapon has nowhere to go and stays out of sight.
            for (int i = Spots.Length; i < items.Count; i++) items[i].racked.root.SetActive(false);
        }

        /// <summary>Shows a weapon on the back, or hides it while it is in the hand.</summary>
        public void Show(WeaponSlot slot, bool shown)
        {
            if (slot == null || !_racked.TryGetValue(slot, out Racked racked) || racked.root == null) return;
            if (shown)
            {
                // The paint follows the weapon in the hand, which a skin may have changed.
                foreach ((Renderer from, MeshRenderer to) in racked.parts)
                    if (from != null && to != null) to.sharedMaterials = from.sharedMaterials;
            }

            if (racked.root.activeSelf != shown) racked.root.SetActive(shown);
        }

        /// <summary>Whether the weapon is shown on the back right now.</summary>
        public bool IsOnBack(WeaponSlot slot) =>
            slot != null && _racked.TryGetValue(slot, out Racked racked) && racked.root != null && racked.root.activeInHierarchy;

        /// <summary>The copy of a weapon on the back, or null when it has none.</summary>
        public Transform CopyOf(WeaponSlot slot) =>
            slot != null && _racked.TryGetValue(slot, out Racked racked) && racked.root != null ? racked.root.transform : null;

        public void Clear()
        {
            foreach (Racked racked in _racked.Values)
                if (racked.root != null) Object.Destroy(racked.root);
            _racked.Clear();
        }

        // ---- Layout ----

        delegate (Vector3 place, Vector3 along) Spot(Bounds back);

        /// <summary>
        /// Where the weapons go, biggest first, in the mech's space: the middle of each and the way its length runs.
        /// The depth is filled in afterwards.
        /// </summary>
        static readonly Spot[] Spots =
        {
            b => (new Vector3(b.center.x, b.max.y - b.extents.y * 0.45f, 0f), new Vector3(0.8f, 1f, 0f).normalized),
            b => (new Vector3(b.center.x, b.max.y - b.extents.y * 0.45f, 0f), new Vector3(-0.8f, 1f, 0f).normalized),
            b => (new Vector3(b.center.x + b.extents.x * 0.6f, b.center.y, 0f), Vector3.up),
            b => (new Vector3(b.center.x - b.extents.x * 0.6f, b.center.y, 0f), Vector3.up),
            b => (new Vector3(b.center.x, b.min.y + b.extents.y * 0.15f, 0f), Vector3.right),
        };

        /// <summary>Lays a copy on the back: its length along the spot, its thinnest side against the back.</summary>
        static void Hang(Transform copy, Vector3 size, Transform mech, Transform chest, Vector3 place, Vector3 along)
        {
            Vector3 length = Axis(size, longest: true);
            Vector3 depth = Axis(size, longest: false);
            Quaternion inMech = Quaternion.LookRotation(along, Vector3.back) *
                                Quaternion.Inverse(Quaternion.LookRotation(length, depth));
            copy.SetParent(chest, true);
            copy.SetPositionAndRotation(mech.TransformPoint(place), mech.rotation * inMech);
        }

        // ---- Copies ----

        /// <summary>
        /// A still copy of the model in the hand, centred on its own root, in the space of the model's holder.
        /// Every part of a mech is skinned to the skeleton standing in its rest pose, so the parts' meshes as they
        /// are stored already have the shape they have in the hand.
        /// </summary>
        static Racked Copy(Transform holder, out Bounds bounds)
        {
            bounds = default;
            SkinnedMeshRenderer[] parts = holder.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            MeshFilter[] solids = holder.GetComponentsInChildren<MeshFilter>(true);
            if (parts.Length == 0 && solids.Length == 0) return null;

            var racked = new Racked { root = new GameObject($"Back_{holder.name}") };
            racked.root.layer = holder.gameObject.layer;
            Transform root = racked.root.transform;
            root.SetParent(holder, false);
            var model = new GameObject("Model").transform;
            model.gameObject.layer = holder.gameObject.layer;
            model.SetParent(root, false);

            bool any = false;
            foreach (SkinnedMeshRenderer part in parts)
                Add(part.sharedMesh, part, part.transform, holder, model, racked, ref bounds, ref any);
            foreach (MeshFilter solid in solids)
                if (solid.TryGetComponent(out MeshRenderer renderer))
                    Add(solid.sharedMesh, renderer, solid.transform, holder, model, racked, ref bounds, ref any);

            if (!any)
            {
                Object.Destroy(racked.root);
                return null;
            }

            // The root sits in the middle of the weapon, so it turns about its middle.
            model.localPosition = -bounds.center;
            return racked;
        }

        static void Add(Mesh mesh, Renderer from, Transform part, Transform holder, Transform model, Racked racked,
            ref Bounds bounds, ref bool any)
        {
            if (mesh == null) return;
            Matrix4x4 toHolder = holder.worldToLocalMatrix * part.localToWorldMatrix;

            var piece = new GameObject(part.name);
            piece.layer = model.gameObject.layer;
            piece.transform.SetParent(model, false);
            piece.transform.localPosition = toHolder.GetColumn(3);
            piece.transform.localRotation = toHolder.rotation;
            piece.transform.localScale = toHolder.lossyScale;
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = from.sharedMaterials;
            renderer.shadowCastingMode = from.shadowCastingMode;
            racked.parts.Add((from, renderer));

            Bounds local = mesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = toHolder.MultiplyPoint3x4(Corner(local, corner));
                if (!any) bounds = new Bounds(point, Vector3.zero);
                else bounds.Encapsulate(point);
                any = true;
            }
        }

        static Vector3 Corner(Bounds b, int i) => new Vector3(
            (i & 1) == 0 ? b.min.x : b.max.x,
            (i & 2) == 0 ? b.min.y : b.max.y,
            (i & 4) == 0 ? b.min.z : b.max.z);

        static float Longest(Vector3 size) => Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        static float Thinnest(Vector3 size) => Mathf.Min(size.x, Mathf.Min(size.y, size.z));

        /// <summary>The axis along which the box is longest, or thinnest.</summary>
        static Vector3 Axis(Vector3 size, bool longest)
        {
            float x = size.x, y = size.y, z = size.z;
            if (longest)
            {
                if (x >= y && x >= z) return Vector3.right;
                return y >= z ? Vector3.up : Vector3.forward;
            }

            if (x <= y && x <= z) return Vector3.right;
            return y <= z ? Vector3.up : Vector3.forward;
        }
    }
}
