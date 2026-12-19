using System;
using UnityEngine;

namespace Mech
{
    /// <summary>One body a mech can wear: its own shape on the shared skeleton. It changes no numbers.</summary>
    [Serializable]
    public sealed class MechBodyEntry
    {
        public string id;
        public string name;
        [TextArea] public string description;
        [Tooltip("Holds every mesh of this body. Only the body the mech wears is switched on.")]
        public GameObject root;
    }

    /// <summary>
    /// Swaps the body a mech wears. Every body is skinned to the same skeleton, so the animation, the weapons
    /// and the paint of the skin carry over from one to the next.
    /// </summary>
    public sealed class MechBody : MonoBehaviour
    {
        public MechBodyEntry[] bodies = Array.Empty<MechBodyEntry>();
        public string startingBody;

        /// <summary>Id of the body the mech wears.</summary>
        public string Current { get; private set; }

        void Awake()
        {
            if (string.IsNullOrEmpty(Current)) Current = startingBody;
        }

        public MechBodyEntry Find(string id)
        {
            foreach (MechBodyEntry body in bodies)
                if (body.id == id) return body;
            return null;
        }

        /// <returns>False when there is no body with that id. The mech keeps what it wears.</returns>
        public bool Apply(string id)
        {
            if (Find(id) == null) return false;
            foreach (MechBodyEntry body in bodies)
                if (body.root != null) body.root.SetActive(body.id == id);
            Current = id;
            return true;
        }
    }
}
