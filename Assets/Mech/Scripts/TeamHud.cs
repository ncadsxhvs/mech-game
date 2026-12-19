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

        [Header("Allies")]
        [Tooltip("One tag per blue bot, in the order of the match's blue bots.")]
        public RectTransform[] allyTags = System.Array.Empty<RectTransform>();
        [Tooltip("The health bar of each tag. Its right anchor is the ally's health from 0 to 1.")]
        public RectTransform[] allyHealthFills = System.Array.Empty<RectTransform>();
        [Tooltip("How far above an ally's aim point its tag floats, in metres.")]
        public float heightOffset = 1.45f;

        Canvas _canvas;
        int _shownBlue = int.MinValue;
        int _shownRed = int.MinValue;
        int _shownSizes = int.MinValue;

        void LateUpdate()
        {
            if (match == null) return;
            ShowScore();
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
            if (sizes != null) sizes.text = $"{blue} VS {red}";
        }

        void Place(int index, Damageable ally)
        {
            RectTransform tag = allyTags[index];
            if (tag == null) return;

            bool visible = false;
            // A destroyed ally is hidden until it comes back, and so is one behind the camera.
            if (ally != null && ally.isActiveAndEnabled && ally.IsAlive && worldCamera != null && canvasRect != null)
            {
                Vector3 screen = worldCamera.WorldToScreenPoint(ally.AimPoint + Vector3.up * heightOffset);
                if (screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        canvasRect, screen, CanvasCamera(), out Vector2 local))
                {
                    visible = true;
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
