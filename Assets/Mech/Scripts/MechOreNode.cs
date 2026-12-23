using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// A deposit of ore in a resource raid. Its colour shows its tier to everybody; its value stays hidden until
    /// a team marks it, and then only that team knows it. Each team can mark a deposit once, and the share of
    /// the value it banks for that is paid out whatever else happens. What the marks leave is mined: a team
    /// that marked the deposit can call a mining crew to it, and if the crew lasts, that team takes the rest
    /// and the deposit is spent.
    /// </summary>
    public sealed class MechOreNode : MonoBehaviour
    {
        /// <summary>Every deposit in the fight, the ones that came up this match only.</summary>
        public static readonly List<MechOreNode> All = new List<MechOreNode>();

        [Tooltip("A core deposit is always on the map. A random one is only out if the match picked its spot.")]
        public bool core;
        [Tooltip("How far from the middle of the deposit, on the ground, a mech can be and still work on it.")]
        public float reach = 5f;

        [Header("Looks")]
        [Tooltip("Take the colour of the tier. Lit with it too.")]
        public Renderer[] crystals = System.Array.Empty<Renderer>();
        [Tooltip("Scaled with the tier, so a richer deposit stands taller.")]
        public Transform crystalRoot;
        public Light glow;
        [Tooltip("Shown while a team marks the deposit: a ring on the ground that fills as the mark goes on.")]
        public Transform markRing;

        public MechOreTier Tier { get; private set; }

        /// <summary>
        /// What the whole deposit is worth. Hidden from the pilot until their team marks it: the HUD asks
        /// <see cref="KnownTo"/> before it shows this.
        /// </summary>
        public int Value { get; private set; }

        /// <summary>The mech marking the deposit right now, or null.</summary>
        public MechMarker Marker { get; internal set; }

        /// <summary>The crew mining the deposit right now, or null.</summary>
        public MechMiningCrew Crew { get; internal set; }

        /// <summary>A crew mined everything the marks left. Nothing more comes out of it.</summary>
        public bool Spent { get; private set; }

        readonly bool[] _marked = new bool[2];
        readonly float[] _share = new float[2];
        static readonly int s_BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int s_EmissionColor = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock _block;
        Vector3 _crystalScale = Vector3.one;
        float _spentFade;

        public bool MarkedBy(Team team) => _marked[(int)team];

        /// <summary>The part of the value a team banked by marking the deposit, from 0 to 1.</summary>
        public float ShareOf(Team team) => _share[(int)team];

        /// <summary>The team knows what the deposit is worth: it marked it.</summary>
        public bool KnownTo(Team team) => MarkedBy(team);

        /// <summary>What a crew takes out of the deposit: the value less what the marks banked.</summary>
        public int Remainder => Spent ? 0 : Mathf.Max(0, Mathf.RoundToInt(Value * (1f - _share[0] - _share[1])));

        /// <summary>Where to stand to work on the deposit: on its near side, well inside its reach.</summary>
        public Vector3 ApproachFrom(Vector3 from)
        {
            Vector3 away = from - transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.back;
            return transform.position + away.normalized * (reach * 0.7f);
        }

        /// <summary>Whether a mech standing at a place could work on the deposit.</summary>
        public bool InReach(Vector3 place)
        {
            Vector3 offset = place - transform.position;
            if (Mathf.Abs(offset.y) > 4f) return false;
            offset.y = 0f;
            return offset.sqrMagnitude <= reach * reach;
        }

        /// <summary>Gives the deposit its tier and what it is worth, as the match rolled them.</summary>
        public void Setup(MechOreTier tier, int value)
        {
            Tier = tier;
            Value = value;
            _marked[0] = _marked[1] = false;
            _share[0] = _share[1] = 0f;
            Spent = false;
            _spentFade = 0f;
            Marker = null;
            Crew = null;
            // A richer deposit stands taller. Core deposits were built big already.
            float scale = core ? 1f : 0.8f + 0.1f * (int)tier;
            _crystalScale = Vector3.one * scale;
            if (crystalRoot != null) crystalRoot.localScale = _crystalScale;
            Paint(MechOres.Colour(tier), 1f);
        }

        internal void Mark(Team team, float share)
        {
            _marked[(int)team] = true;
            _share[(int)team] = share;
        }

        internal void Spend()
        {
            Spent = true;
            Crew = null;
        }

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        void OnDisable()
        {
            All.Remove(this);
            Marker = null;
        }

        void Update()
        {
            if (Marker != null && !Marker.isActiveAndEnabled) Marker = null;

            if (markRing != null)
            {
                bool marking = Marker != null && Marker.Marking;
                if (markRing.gameObject.activeSelf != marking) markRing.gameObject.SetActive(marking);
                if (marking)
                {
                    float grown = Mathf.Lerp(0.2f, 1f, Marker.Progress01) * reach * 2f;
                    markRing.localScale = new Vector3(grown, markRing.localScale.y, grown);
                }
            }

            // The crystals wear down while a crew mines them.
            float mined = Spent ? 1f : Crew != null && Crew.Landed ? Crew.Progress01 : 0f;
            if (Spent && _spentFade < 1f)
            {
                // A spent deposit dims to grey and sinks a little more.
                _spentFade = Mathf.MoveTowards(_spentFade, 1f, Time.deltaTime * 0.5f);
                Paint(Color.Lerp(MechOres.Colour(Tier), new Color(0.35f, 0.35f, 0.38f), _spentFade), 1f - _spentFade);
            }

            if (crystalRoot != null)
                crystalRoot.localScale = _crystalScale * (1f - 0.3f * mined) * Mathf.Lerp(1f, 0.8f, _spentFade);

            if (glow != null && !Spent)
            {
                // A slow pulse, so a deposit catches the eye from across the basin.
                float pulse = 0.8f + 0.2f * Mathf.Sin(Time.time * 1.6f + transform.position.x);
                glow.intensity = (core ? 3f : 1.6f + 0.25f * (int)Tier) * pulse;
            }
        }

        void Paint(Color colour, float light)
        {
            _block ??= new MaterialPropertyBlock();
            foreach (Renderer crystal in crystals)
            {
                if (crystal == null) continue;
                crystal.GetPropertyBlock(_block);
                _block.SetColor(s_BaseColor, colour);
                _block.SetColor(s_EmissionColor, colour * (0.9f * light));
                crystal.SetPropertyBlock(_block);
            }

            if (glow != null)
            {
                glow.color = colour;
                glow.enabled = light > 0.05f;
            }
        }
    }
}
