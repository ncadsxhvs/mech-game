using TMPro;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// The team side of the HUD: the score of both teams, and a tag with a health bar floating over each ally
    /// so the pilot can tell friend from foe at a glance.
    /// </summary>
    public sealed class TeamHud : MonoBehaviour
    {
        public MechMatch match;
        public Camera worldCamera;
        public RectTransform canvasRect;

        [Header("Score")]
        public TMP_Text blueScore;
        public TMP_Text redScore;
        [Tooltip("How many mechs each side has, as in 3 VS 2.")]
        public TMP_Text sizes;
        [Tooltip("The time left in the match, and under it what wins it.")]
        public TMP_Text clock;
        public TMP_Text goal;
        [Tooltip("The clock turns this colour in the last half minute.")]
        public Color lastSecondsColor = new Color(1f, 0.45f, 0.35f);

        [Header("Allies")]
        [Tooltip("One tag per blue bot, in the order of the match's blue bots.")]
        public RectTransform[] allyTags = System.Array.Empty<RectTransform>();
        [Tooltip("The word on each tag. Says ALLY, or the pilot's name when a friend flies the mech online.")]
        public TMP_Text[] allyNames = System.Array.Empty<TMP_Text>();
        [Tooltip("The health bar of each tag. Its right anchor is the ally's health from 0 to 1.")]
        public RectTransform[] allyHealthFills = System.Array.Empty<RectTransform>();
        [Tooltip("How far above an ally's aim point its tag floats, in metres.")]
        public float heightOffset = 1.45f;

        Canvas _canvas;
        int _shownBlue = int.MinValue;
        int _shownRed = int.MinValue;
        int _shownSizes = int.MinValue;
        int _shownSeconds = int.MinValue;
        int _shownGoal = int.MinValue;
        Color _clockColor;
        Vector2 _goalHome, _clockHome;
        TextAlignmentOptions _clockAlignment;
        bool _goalPlaced;

        void Awake()
        {
            if (clock != null) _clockColor = clock.color;
        }

        void OnEnable() => MechSettings.Changed += Forget;
        void OnDisable() => MechSettings.Changed -= Forget;

        /// <summary>The language may have changed, so what is in words is written again.</summary>
        void Forget() => _shownSizes = _shownGoal = int.MinValue;

        void LateUpdate()
        {
            if (match == null) return;
            ShowScore();
            ShowClock();
            for (int i = 0; i < allyTags.Length; i++)
                Place(i, i < match.blueBots.Length ? match.blueBots[i] : null);
        }

        void ShowScore()
        {
            if (match.BlueScore != _shownBlue)
            {
                _shownBlue = match.BlueScore;
                if (blueScore != null) blueScore.text = _shownBlue.ToString();
            }

            if (match.RedScore != _shownRed)
            {
                _shownRed = match.RedScore;
                if (redScore != null) redScore.text = _shownRed.ToString();
            }

            int blue = match.BlueCount, red = match.RedCount;
            int key = blue * 10 + red;
            if (key == _shownSizes) return;
            _shownSizes = key;
            if (sizes != null) sizes.text = MechText.F("{0} VS {1}", blue, red);
        }

        void ShowClock()
        {
            // Practice has no clock and nothing to reach.
            bool contest = match.IsContest;
            int seconds = contest && match.timeLimit > 0f ? Mathf.CeilToInt(match.TimeLeft) : -1;
            if (seconds != _shownSeconds)
            {
                _shownSeconds = seconds;
                if (clock != null)
                {
                    clock.text = seconds < 0 ? string.Empty : $"{seconds / 60}:{seconds % 60:00}";
                    clock.color = seconds >= 0 && seconds <= 30 ? lastSecondsColor : _clockColor;
                }
            }

            int limit = contest ? match.scoreLimit : -1;
            if (limit == _shownGoal) return;
            _shownGoal = limit;
            if (goal == null) return;
            goal.text = limit < 0 ? MechText.T("PRACTICE") : limit == 0 ? string.Empty : MechText.F("FIRST TO {0}", limit);
            // With no clock beside it, the word sits in the middle of the strip, and so does a clock with no
            // word beside it.
            if (!_goalPlaced)
            {
                _goalHome = goal.rectTransform.anchoredPosition;
                if (clock != null)
                {
                    _clockHome = clock.rectTransform.anchoredPosition;
                    _clockAlignment = clock.alignment;
                }
            }

            _goalPlaced = true;
            goal.rectTransform.anchoredPosition = seconds < 0 ? new Vector2(0f, _goalHome.y) : _goalHome;
            if (clock != null)
            {
                bool alone = seconds >= 0 && limit == 0;
                clock.rectTransform.anchoredPosition = alone ? new Vector2(0f, _clockHome.y) : _clockHome;
                clock.alignment = alone ? TextAlignmentOptions.Center : _clockAlignment;
            }
        }

        void Place(int index, Damageable ally)
        {
            RectTransform tag = allyTags[index];
            if (tag == null) return;
            if (index < allyNames.Length && allyNames[index] != null && match != null)
            {
                string pilot = ally != null ? match.PilotName(ally) : null;
                string word = pilot ?? MechText.T("ALLY");
                if (allyNames[index].text != word) allyNames[index].text = word;
            }

            bool visible = false;
            // A destroyed ally is hidden until it comes back, and so is one behind the camera.
            if (ally != null && ally.isActiveAndEnabled && ally.IsAlive && worldCamera != null && canvasRect != null)
            {
                Vector3 screen = worldCamera.WorldToScreenPoint(ally.AimPoint + Vector3.up * (heightOffset * ally.transform.lossyScale.y));
                if (screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        canvasRect, screen, CanvasCamera(), out Vector2 local) && canvasRect.rect.Contains(local))
                {
                    visible = true;
                    // Kept whole on the screen: a tag half off the edge reads as a broken word.
                    Rect bounds = canvasRect.rect;
                    Vector2 half = tag.rect.size * 0.5f;
                    local.x = Mathf.Clamp(local.x, bounds.xMin + half.x, bounds.xMax - half.x);
                    local.y = Mathf.Clamp(local.y, bounds.yMin + half.y, bounds.yMax - half.y);
                    tag.anchoredPosition = local;
                    if (index < allyHealthFills.Length && allyHealthFills[index] != null)
                    {
                        RectTransform fill = allyHealthFills[index];
                        Vector2 max = fill.anchorMax;
                        max.x = ally.Health01;
                        fill.anchorMax = max;
                    }
                }
            }

            if (tag.gameObject.activeSelf != visible) tag.gameObject.SetActive(visible);
        }

        /// <summary>Overlay canvases convert screen points without a camera, the other modes need theirs.</summary>
        Camera CanvasCamera()
        {
            if (_canvas == null) _canvas = canvasRect.GetComponent<Canvas>();
            return _canvas == null || _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;
        }
    }
}
