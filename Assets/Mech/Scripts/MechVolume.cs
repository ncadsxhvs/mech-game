using UnityEngine;

namespace Mech
{
    /// <summary>Which volume slider of the settings screen a sound answers to.</summary>
    public enum VolumeChannel
    {
        Music,
        Effects,
    }

    /// <summary>
    /// Keeps an audio source as loud as the settings ask for: its own volume, as it was mixed, times the
    /// slider of its channel.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class MechVolume : MonoBehaviour
    {
        public VolumeChannel channel = VolumeChannel.Effects;
        [Tooltip("How loud the source is with its slider all the way up.")]
        [Range(0f, 1f)] public float baseVolume = 1f;
        [Tooltip("Heard on the pause screen, where the fight falls silent: music and the clicks of buttons.")]
        public bool playsWhilePaused;

        AudioSource _source;

        /// <summary>The slider of a channel, from 0 to 1.</summary>
        public static float Of(VolumeChannel channel) =>
            channel == VolumeChannel.Music ? MechSettings.Data.music : MechSettings.Data.effects;

        void Awake()
        {
            _source = GetComponent<AudioSource>();
            // Not something a scene can hold, so it is set as the scene starts.
            _source.ignoreListenerPause = playsWhilePaused;
        }

        void OnEnable()
        {
            MechSettings.Changed += Apply;
            Apply();
        }

        void OnDisable() => MechSettings.Changed -= Apply;

        void Apply() => _source.volume = baseVolume * Of(channel);
    }
}
