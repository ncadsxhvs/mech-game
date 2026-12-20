using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// What the pilot sees while the mech is destroyed: who destroyed it, and the three mech types to come
    /// back as, each marked with how it fares against the mech that did it. The type keys pick one, and the
    /// mech relaunches as that type.
    /// </summary>
    public sealed class MechRespawnScreen : MonoBehaviour
    {
        [Header("Sources")]
        public Damageable player;
        public MechRespawn respawn;
        public MechTypeKit typeKit;
        public MechMatch match;

        [Header("Screen")]
        [Tooltip("Everything of the screen. Shown while the mech is destroyed.")]
        public GameObject panel;
        [Tooltip("Who destroyed the mech.")]
        public TMP_Text killerText;
        [Tooltip("One box per playable type, in the order of MechTypes.Playable.")]
        public Image[] typeBoxes = System.Array.Empty<Image>();
        [Tooltip("The key and the name of each type.")]
        public TMP_Text[] typeNames = System.Array.Empty<TMP_Text>();
        [Tooltip("How each type fares against the mech that destroyed the pilot.")]
        public TMP_Text[] typeNotes = System.Array.Empty<TMP_Text>();

        public Color idleColor = new Color(0f, 0f, 0f, 0.55f);
        public Color selectedColor = new Color(1f, 1f, 1f, 0.92f);
        public Color advantageColor = new Color(0.45f, 1f, 0.5f);
        public Color disadvantageColor = new Color(1f, 0.4f, 0.35f);

        /// <summary>The screen is up.</summary>
        public bool IsShown => panel != null && panel.activeSelf;
        /// <summary>The type the mech relaunches as, as the screen shows it.</summary>
        public MechType Picked => typeKit == null ? MechType.None
            : typeKit.PendingType != MechType.None ? typeKit.PendingType
            : typeKit.Current;

        Damageable _killer;
        MechType _killerType;
        MechType _shownPick;
        bool _stale = true;

        void Awake()
        {
            if (panel != null) panel.SetActive(false);
        }

        void OnEnable()
        {
            Damageable.AnyDestroyed += OnDestroyed;
            MechSettings.Changed += Forget;
        }

        void OnDisable()
        {
            Damageable.AnyDestroyed -= OnDestroyed;
            MechSettings.Changed -= Forget;
        }

        /// <summary>The language may have changed, so everything in words is written again.</summary>
        void Forget() => _stale = true;

        void OnDestroyed(Damageable victim, DamageInfo info)
        {
            if (victim != player) return;
            _killer = info.source != null ? info.source.GetComponent<Damageable>() : null;
            // The type it had when it struck: a bot may come back as another one.
            _killerType = _killer != null ? _killer.type : MechType.None;
            _stale = true;
        }

        void LateUpdate()
        {
            if (panel == null || respawn == null) return;
            bool down = respawn.IsDown;
            if (panel.activeSelf != down) panel.SetActive(down);
            if (!down) return;

            MechType pick = Picked;
            if (!_stale && pick == _shownPick) return;
            _stale = false;
            _shownPick = pick;
            Write(pick);
        }

        void Write(MechType pick)
        {
            if (killerText != null)
            {
                string name = match != null ? match.Callsign(_killer) : null;
                killerText.text = name == null ? string.Empty
                    : _killerType == MechType.None ? MechText.F("Destroyed by {0}", name)
                    : MechText.F("Destroyed by {0}, a {1}", name, MechTypes.Label(_killerType));
            }

            for (int i = 0; i < MechTypes.Playable.Length; i++)
            {
                MechType type = MechTypes.Playable[i];
                bool selected = type == pick;
                if (i < typeBoxes.Length && typeBoxes[i] != null) typeBoxes[i].color = selected ? selectedColor : idleColor;
                if (i < typeNames.Length && typeNames[i] != null)
                {
                    typeNames[i].text = $"F{i + 1}  {MechTypes.Label(type)}";
                    typeNames[i].color = selected ? Color.black : MechTypes.Colour(type);
                }

                if (i >= typeNotes.Length || typeNotes[i] == null) continue;
                int matchup = MechTypes.Matchup(type, _killerType);
                typeNotes[i].text = matchup > 0 ? MechText.T("STRONG") : matchup < 0 ? MechText.T("WEAK") : string.Empty;
                typeNotes[i].color = matchup > 0 ? advantageColor : disadvantageColor;
            }
        }
    }
}
