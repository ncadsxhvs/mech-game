using TMPro;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// What the pilot sees of the chests. Under the aim point: the key to press when they stand by the other
    /// team's chest, then a bar while they unlock it, and why it stopped if it did. At the top of the screen:
    /// a warning while an enemy works on their own team's chest, and word while a teammate works on the other.
    /// </summary>
    public sealed class MechChestHud : MonoBehaviour
    {
        public Damageable player;
        public MechUnlocker unlocker;

        [Header("Under the aim")]
        public GameObject panel;
        public TMP_Text prompt;
        public GameObject bar;
        [Tooltip("Its right anchor is how far the unlock has come.")]
        public RectTransform barFill;

        [Header("At the top")]
        public TMP_Text news;

        [Tooltip("Seconds the reason an unlock stopped stays on screen.")]
        public float stopNoticeSeconds = 2f;
        public Color promptColor = Color.white;
        public Color unlockColor = new Color(1f, 0.7f, 0.3f);
        public Color stoppedColor = new Color(1f, 0.45f, 0.4f);
        public Color dangerColor = new Color(1f, 0.35f, 0.3f);
        public Color allyColor = new Color(0.45f, 0.75f, 1f);

        float _stoppedAt = float.NegativeInfinity;
        MechMatch _match;
        MechUnlocker.StopReason _stopReason;

        void OnEnable() => MechUnlocker.Stopped += OnStopped;
        void OnDisable() => MechUnlocker.Stopped -= OnStopped;

        void OnStopped(MechUnlocker who)
        {
            if (who != unlocker) return;
            _stopReason = who.LastStop;
            _stoppedAt = Time.time;
        }

        void LateUpdate()
        {
            if (_match == null) _match = FindAnyObjectByType<MechMatch>();
            // Over is over: the result screen says how it ended.
            if (player == null || MechChest.All.Count == 0 || (_match != null && _match.IsOver))
            {
                Show(null, promptColor, -1f);
                if (news != null) news.gameObject.SetActive(false);
                return;
            }

            ShowOwnWork();
            ShowNews();
        }

        void ShowOwnWork()
        {
            if (unlocker == null)
            {
                Show(null, promptColor, -1f);
                return;
            }

            if (unlocker.Unlocking)
            {
                Show(MechText.F("UNLOCKING THE ENEMY CHEST  {0:0.0}", unlocker.SecondsLeft), unlockColor,
                    unlocker.Progress01);
                return;
            }

            if (Time.time - _stoppedAt < stopNoticeSeconds && _stopReason != MechUnlocker.StopReason.MatchOver)
            {
                Show(MechText.T(_stopReason == MechUnlocker.StopReason.KnockedDown ? "UNLOCK STOPPED - KNOCKED DOWN"
                    : _stopReason == MechUnlocker.StopReason.Destroyed ? "UNLOCK STOPPED - DESTROYED"
                    : "UNLOCK STOPPED - TOO FAR FROM THE CHEST"), stoppedColor, -1f);
                return;
            }

            Show(unlocker.CanStart ? MechText.F("{0}  UNLOCK THE ENEMY CHEST", MechKeys.Label(MechKey.Unlock)) : null,
                promptColor, -1f);
        }

        void ShowNews()
        {
            if (news == null) return;
            MechChest own = MechChest.Of(player.team);
            MechChest theirs = MechChest.EnemyOf(player.team);
            string text = null;
            Color color = dangerColor;
            if (own != null && own.Unlocker != null)
            {
                text = MechText.F("ENEMY UNLOCKING YOUR CHEST  {0:0.0}", own.Unlocker.SecondsLeft);
                // Blinks, so it is seen out of the corner of the eye.
                color.a = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 6f));
            }
            else if (theirs != null && theirs.Unlocker != null && theirs.Unlocker != unlocker)
            {
                text = MechText.F("ALLY UNLOCKING THE ENEMY CHEST  {0:0.0}", theirs.Unlocker.SecondsLeft);
                color = allyColor;
            }

            news.gameObject.SetActive(text != null);
            if (text == null) return;
            news.text = text;
            news.color = color;
        }

        /// <summary>Shows a line under the aim, with the bar at a value from 0 to 1, or without it when negative.</summary>
        void Show(string text, Color color, float progress)
        {
            if (panel != null) panel.SetActive(text != null);
            if (text == null) return;
            prompt.text = text;
            prompt.color = color;
            if (bar != null) bar.SetActive(progress >= 0f);
            if (barFill != null && progress >= 0f) barFill.anchorMax = new Vector2(progress, 1f);
        }
    }
}
