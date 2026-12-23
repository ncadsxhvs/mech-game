using TMPro;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// What the pilot sees while the mech is destroyed: who destroyed it, and how the pilot's own character
    /// fares against the type of the mech that did it.
    /// </summary>
    public sealed class MechRespawnScreen : MonoBehaviour
    {
        [Header("Sources")]
        public Damageable player;
        public MechRespawn respawn;
        public MechMatch match;

        [Header("Screen")]
        [Tooltip("Everything of the screen. Shown while the mech is destroyed.")]
        public GameObject panel;
        [Tooltip("Who destroyed the mech.")]
        public TMP_Text killerText;
        [Tooltip("How the pilot's type fares against the type of the mech that destroyed it.")]
        public TMP_Text matchupText;

        public Color advantageColor = new Color(0.45f, 1f, 0.5f);
        public Color disadvantageColor = new Color(1f, 0.4f, 0.35f);
        public Color evenColor = new Color(1f, 1f, 1f, 0.6f);

        /// <summary>The screen is up.</summary>
        public bool IsShown => panel != null && panel.activeSelf;

        Damageable _killer;
        MechType _killerType;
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
            _killerType = _killer != null ? _killer.type : MechType.None;
            _stale = true;
        }

        void LateUpdate()
        {
            if (panel == null || respawn == null) return;
            bool down = respawn.ShowsDown;
            if (panel.activeSelf != down) panel.SetActive(down);
            if (!down || !_stale) return;
            _stale = false;
            Write();
        }

        void Write()
        {
            if (killerText != null)
            {
                string name = match != null ? match.Callsign(_killer) : null;
                killerText.text = name == null ? string.Empty
                    : _killerType == MechType.None ? MechText.F("Destroyed by {0}", name)
                    : MechText.F("Destroyed by {0}, a {1}", name, MechTypes.Label(_killerType));
            }

            if (matchupText == null) return;
            MechType own = player != null ? player.type : MechType.None;
            if (own == MechType.None || _killerType == MechType.None)
            {
                matchupText.text = string.Empty;
                return;
            }

            int matchup = MechTypes.Matchup(own, _killerType);
            matchupText.text = matchup > 0 ? MechText.F("Your {0} is STRONG against it", MechTypes.Label(own))
                : matchup < 0 ? MechText.F("Your {0} is WEAK against it", MechTypes.Label(own))
                : MechText.F("Your {0} is an even match for it", MechTypes.Label(own));
            matchupText.color = matchup > 0 ? advantageColor : matchup < 0 ? disadvantageColor : evenColor;
        }
    }
}
