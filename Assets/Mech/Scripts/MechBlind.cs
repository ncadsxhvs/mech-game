using UnityEngine;

namespace Mech
{
    /// <summary>
    /// What a flashbang does to a mech: for a while it cannot track or lock anything. The player's screen goes
    /// white for as long, a bot loses sight of its enemy.
    /// </summary>
    public sealed class MechBlind : MonoBehaviour
    {
        [Tooltip("Seconds at the end of the blindness over which the sight comes back.")]
        public float fadeSeconds = 1f;

        public bool IsBlinded => Time.time < _until;
        /// <summary>1 while fully blind, falling to 0 over the last moments.</summary>
        public float Strength01 =>
            !IsBlinded ? 0f : fadeSeconds > 0f ? Mathf.Clamp01((_until - Time.time) / fadeSeconds) : 1f;

        float _until;

        /// <summary>Blinds the mech for this long from now. Never shortens a longer blindness.</summary>
        public void Blind(float seconds) => _until = Mathf.Max(_until, Time.time + seconds);

        public void Clear() => _until = 0f;
    }
}
