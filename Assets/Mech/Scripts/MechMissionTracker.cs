using UnityEngine;

namespace Mech
{
    /// <summary>Counts what the pilot does in a battle toward the daily missions.</summary>
    public sealed class MechMissionTracker : MonoBehaviour
    {
        public MechMatch match;

        void OnEnable()
        {
            Damageable.AnyDestroyed += OnDestroyed;
            if (match != null) match.Ended += OnEnded;
        }

        void OnDisable()
        {
            Damageable.AnyDestroyed -= OnDestroyed;
            if (match != null) match.Ended -= OnEnded;
        }

        void OnDestroyed(Damageable victim, DamageInfo info)
        {
            if (match == null || match.player == null || victim.practice || info.source != match.player.gameObject) return;
            // Mechs only: a raid's mining rig is not a mech.
            if (victim.team != match.player.team && victim.GetComponent<MechController>() != null)
                MechMissions.Add(MechMissions.Kills);
        }

        void OnEnded()
        {
            MechMissions.Add(MechMissions.Battles);
            if (match.Result == MechMatch.Outcome.BlueWins) MechMissions.Add(MechMissions.Wins);
        }
    }
}
