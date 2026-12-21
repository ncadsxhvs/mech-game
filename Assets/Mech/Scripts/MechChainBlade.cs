using UnityEngine;

namespace Mech
{
    /// <summary>
    /// A blade on a chain. In the hand it sits on its hilt like a short sword. A swing throws it out to the end
    /// of the chain, and the chain follows the wrist the way a chain does: every link turns after the one
    /// before it, a little late, so the blade trails the hand through a cut and whips round after it. When the
    /// cut is over the chain reels the blade back in.
    /// <para>
    /// Purely visual: what a swing hits is decided by <see cref="MechWeapons"/> from the reach and the arc of
    /// the weapon. This runs after <see cref="MechRigAnimator"/> has posed the arm.
    /// </para>
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class MechChainBlade : MonoBehaviour
    {
        public MechWeapons weapons;
        public MechRigAnimator animator;
        [Tooltip("The streak the blade leaves in the air.")]
        public MechBladeTrail trail;

        [Header("Parts")]
        [Tooltip("Holds the links and the blade. Shown only while the blade is out of the hand.")]
        public Transform thrown;
        [Tooltip("The links, from the hand outward. Each is as long as one unit along its Z axis.")]
        public Transform[] links;
        [Tooltip("The blade at the end of the chain. It points along its Z axis.")]
        public Transform head;
        [Tooltip("The blade as it sits on the hilt. Hidden while it is out on the chain.")]
        public GameObject docked;

        [Header("Chain")]
        [Tooltip("Length of the chain at full stretch, from the hand to the blade.")]
        public float length = 7.4f;
        [Tooltip("Length of the blade at the end of the chain.")]
        public float headLength = 0.9f;
        [Tooltip("How quickly a link turns after the one before it.")]
        public float followRate = 30f;
        [Tooltip("The most a link can be bent against the one before it. All links together are how far the blade can trail the hand.")]
        public float maxBendDegrees = 4f;
        [Tooltip("Height above the mech's feet below which the chain does not go. It lies on the ground instead.")]
        public float groundClearance = 0.1f;

        /// <summary>The blade is out of the hand.</summary>
        public bool IsOut { get; private set; }
        /// <summary>Where the point of the blade is, in world space. Only meaningful while it is out.</summary>
        public Vector3 Tip { get; private set; }

        Vector3[] _directions;

        void OnDisable()
        {
            if (IsOut && trail != null) trail.Follow(false, Vector3.zero, Vector3.zero, Color.clear);
            IsOut = false;
            if (thrown != null) thrown.gameObject.SetActive(false);
            if (docked != null) docked.SetActive(true);
        }

        void LateUpdate()
        {
            WeaponSlot lit = weapons != null ? weapons.LitSword : null;
            Transform hand = weapons != null ? weapons.bladePivot : null;
            float out01 = lit != null && lit.chain == this && hand != null ? weapons.BladeLength01 : 0f;
            bool isOut = out01 > 0f && links != null && links.Length > 0;

            if (thrown != null && thrown.gameObject.activeSelf != isOut) thrown.gameObject.SetActive(isOut);
            if (docked != null && docked.activeSelf == isOut) docked.SetActive(!isOut);
            if (!isOut)
            {
                if (IsOut && trail != null) trail.Follow(false, Vector3.zero, Vector3.zero, Color.clear);
                IsOut = false;
                return;
            }

            Vector3 lead = hand.forward;
            if (_directions == null || _directions.Length != links.Length + 1) _directions = new Vector3[links.Length + 1];
            if (!IsOut)
            {
                // Thrown straight out of the hand.
                for (int i = 0; i < _directions.Length; i++) _directions[i] = lead;
            }

            IsOut = true;

            float follow = 1f - Mathf.Exp(-followRate * Time.deltaTime);
            float bend = maxBendDegrees * Mathf.Deg2Rad;
            float segment = length * out01 / links.Length;
            float floor = weapons.transform.position.y + groundClearance;

            Vector3 point = hand.position;
            Vector3 before = lead;
            Vector3 streakFrom = point;
            for (int i = 0; i < links.Length; i++)
            {
                Vector3 direction = Next(i, before, follow, bend);
                Vector3 next = point + direction * segment;
                if (next.y < floor) next.y = floor;

                Vector3 along = next - point;
                float span = along.magnitude;
                Transform link = links[i];
                if (link != null && span > 0.0001f)
                {
                    // Every other link is turned a quarter, the way the links of a chain sit in each other.
                    link.SetPositionAndRotation((point + next) * 0.5f,
                        Quaternion.LookRotation(along / span, Vector3.up) * Quaternion.Euler(0f, 0f, i % 4 < 2 ? 0f : 90f));
                    Vector3 scale = link.localScale;
                    scale.z = span;
                    link.localScale = scale;
                }

                // The streak is the blade's: it starts on the last stretch of the chain.
                if (i == links.Length * 3 / 4) streakFrom = next;
                point = next;
                before = direction;
            }

            Vector3 pointing = Next(links.Length, before, follow, bend);
            Vector3 tip = point + pointing * (headLength * out01);
            if (tip.y < floor) tip.y = floor;
            Vector3 blade = tip - point;
            if (head != null && blade.sqrMagnitude > 0.000001f)
            {
                head.SetPositionAndRotation(point, Quaternion.LookRotation(blade.normalized, Vector3.up));
                head.localScale = Vector3.one * Mathf.Max(0.05f, out01);
            }

            Tip = tip;
            if (trail != null)
                trail.Follow(animator != null && animator.IsCutting, streakFrom, tip, lit.color);
        }

        /// <summary>Turns a link after the one before it, and keeps the bend between the two within what a chain allows.</summary>
        Vector3 Next(int index, Vector3 before, float follow, float bend)
        {
            Vector3 direction = Vector3.Slerp(_directions[index], before, follow);
            direction = Vector3.RotateTowards(before, direction, bend, 0f).normalized;
            _directions[index] = direction;
            return direction;
        }
    }
}
