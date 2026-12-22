using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// A team's chest, at its base. A mech of the other team that stands within reach of it can start
    /// unlocking it, and if it keeps at it for <see cref="unlockSeconds"/> without being knocked down or
    /// destroyed, its team wins the match. The chest shows whose it is by the colour of its trim, and while it
    /// is being unlocked its lid rises and its lamp burns amber.
    /// </summary>
    public sealed class MechChest : MonoBehaviour
    {
        /// <summary>Every chest in the scene.</summary>
        public static readonly List<MechChest> All = new List<MechChest>();

        [Tooltip("The team the chest belongs to. The other team unlocks it.")]
        public Team owner;
        [Tooltip("How far from the chest, on the ground, a mech can be and still work on it.")]
        public float reach = 4.5f;
        [Tooltip("Seconds of unbroken work it takes to unlock.")]
        public float unlockSeconds = 5f;

        [Header("Looks")]
        [Tooltip("Parts that take the colour of the owner's team.")]
        public Renderer[] trim = System.Array.Empty<Renderer>();
        [Tooltip("Turns open about its own x axis as the chest is unlocked.")]
        public Transform lid;
        [Tooltip("Degrees the lid is open when the chest is unlocked.")]
        public float lidOpen = 55f;
        public Light lamp;
        public Color blueColor = new Color(0.25f, 0.6f, 1.6f);
        public Color redColor = new Color(1.6f, 0.3f, 0.25f);
        public Color unlockColor = new Color(1.4f, 0.6f, 0.1f);

        /// <summary>The mech working on the chest right now, or null.</summary>
        public MechUnlocker Unlocker { get; internal set; }

        /// <summary>How far the work on the chest has come, from 0 to 1.</summary>
        public float Progress01 => Unlocker != null ? Unlocker.Progress01 : 0f;

        static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock _block;
        Team _shown = (Team)(-1);
        float _lidAngle;

        /// <summary>The chest of a team, or null on a map without chests.</summary>
        public static MechChest Of(Team team)
        {
            foreach (MechChest chest in All)
                if (chest.owner == team) return chest;
            return null;
        }

        /// <summary>The chest a team's mechs unlock: the other team's.</summary>
        public static MechChest EnemyOf(Team team)
        {
            foreach (MechChest chest in All)
                if (chest.owner != team) return chest;
            return null;
        }

        /// <summary>
        /// Where to stand to work on the chest: on the floor in front of it, well inside its reach. The chest
        /// itself is in the way of anyone heading for its middle.
        /// </summary>
        public Vector3 Approach => transform.position + transform.forward * (reach * 0.5f);

        /// <summary>Whether a mech standing at a place could work on the chest.</summary>
        public bool InReach(Vector3 place)
        {
            Vector3 offset = place - transform.position;
            if (Mathf.Abs(offset.y) > 3f) return false;
            offset.y = 0f;
            return offset.sqrMagnitude <= reach * reach;
        }

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        void OnDisable()
        {
            All.Remove(this);
            Unlocker = null;
        }

        void Update()
        {
            if (Unlocker != null && !Unlocker.isActiveAndEnabled) Unlocker = null;
            if (_shown != owner) ShowOwner();

            float progress = Progress01;
            float angle = Mathf.Lerp(0f, lidOpen, progress);
            _lidAngle = Mathf.MoveTowards(_lidAngle, angle, lidOpen * 2f * Time.deltaTime);
            if (lid != null) lid.localRotation = Quaternion.Euler(-_lidAngle, 0f, 0f);

            if (lamp != null)
            {
                bool working = Unlocker != null;
                // A quick pulse while someone works on it, a slow glow otherwise.
                float pulse = working ? 0.6f + 0.4f * Mathf.Sin(Time.time * 12f) : 0.85f + 0.15f * Mathf.Sin(Time.time * 2f);
                lamp.color = working ? new Color(1f, 0.62f, 0.25f) : owner == Team.Blue ? new Color(0.45f, 0.7f, 1f)
                    : new Color(1f, 0.4f, 0.35f);
                lamp.intensity = (working ? 3f : 1.4f) * pulse;
            }

            ShowTrim(Unlocker != null ? unlockColor : owner == Team.Blue ? blueColor : redColor);
        }

        void ShowOwner()
        {
            _shown = owner;
            ShowTrim(owner == Team.Blue ? blueColor : redColor);
        }

        void ShowTrim(Color color)
        {
            _block ??= new MaterialPropertyBlock();
            foreach (Renderer part in trim)
            {
                if (part == null) continue;
                part.GetPropertyBlock(_block);
                _block.SetColor(s_BaseColor, color);
                part.SetPropertyBlock(_block);
            }
        }
    }
}
