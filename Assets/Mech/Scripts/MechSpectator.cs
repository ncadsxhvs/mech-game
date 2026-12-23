using TMPro;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// The pilot's side of a raid's ending. A destroyed pilot stays down until the match ends, so the camera
    /// follows a teammate still standing, and the attack key moves it on to the next one. Once the other team
    /// is wiped out, the vote key ends the match for the pilot's side.
    /// </summary>
    public sealed class MechSpectator : MonoBehaviour
    {
        public Damageable player;
        public MechInput input;
        public MechCamera view;
        public MechMatch match;
        [Tooltip("Says who the camera follows while the pilot is down.")]
        public TMP_Text caption;
        [Tooltip("Optional. The backing behind the caption, shown with it.")]
        public GameObject backing;

        Damageable _watched;
        bool _wasDown;
        bool _fireWasHeld;

        void LateUpdate()
        {
            MechRaid raid = MechRaid.Current;
            if (raid == null || player == null)
            {
                ShowCaption(false);
                return;
            }

            if (input != null && input.VotePressed) raid.Vote(player.team);

            bool fireHeld = input != null && input.FireHeld;
            bool firePressed = fireHeld && !_fireWasHeld;
            _fireWasHeld = fireHeld;
            bool down = !player.IsAlive && !raid.IsOver;
            if (down && (!_wasDown || _watched == null || !_watched.IsAlive || firePressed)) Watch(Next());
            if (!down && _wasDown) Watch(null);
            _wasDown = down;

            if (caption == null) return;
            // Once the screens about being destroyed are gone.
            MechRespawn respawn = player.GetComponent<MechRespawn>();
            bool show = down && (respawn == null || !respawn.ShowsDown);
            ShowCaption(show);
            if (!show) return;
            string name = _watched != null && match != null ? match.Callsign(_watched) : null;
            caption.text = name == null
                ? MechText.T("OUT UNTIL THE BATTLE ENDS")
                : MechText.F("OUT UNTIL THE BATTLE ENDS  -  WATCHING {0}", name) + "\n" +
                  MechText.F("{0}  NEXT TEAMMATE", MechKeys.Label(MechKey.Fire));
        }

        void ShowCaption(bool show)
        {
            if (caption != null && caption.gameObject.activeSelf != show) caption.gameObject.SetActive(show);
            if (backing != null && backing.activeSelf != show) backing.SetActive(show);
        }

        /// <summary>The next teammate standing after the one watched now, or null when there is none.</summary>
        Damageable Next()
        {
            if (match == null) return null;
            Damageable[] team = player.team == Team.Blue ? match.blueBots : match.redBots;
            int start = System.Array.IndexOf(team, _watched);
            for (int step = 1; step <= team.Length; step++)
            {
                Damageable candidate = team[(start + step + team.Length) % team.Length];
                if (candidate != null && candidate.gameObject.activeSelf && candidate.IsAlive) return candidate;
            }

            return null;
        }

        void Watch(Damageable mech)
        {
            _watched = mech;
            if (view != null) view.target = mech != null ? mech.transform : player.transform;
        }
    }
}
