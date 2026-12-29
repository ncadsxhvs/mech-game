using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Mech
{
    /// <summary>
    /// Asks the pilot, on their way into a battle from the teams page, whether to draw a fortune slip first.
    /// Drawing plays its own scene over the lobby: a bamboo cylinder is shaken, one stick leaps out, and the
    /// slip it names drops in on its cord and swings to rest. An upper slip raises the mech's base stats by a
    /// tenth for the battle, a lower one cuts them by a tenth, see <see cref="MechFortunes"/>. Once drawn, a
    /// slip stands: the only way on is into the battle.
    /// In an online room every pilot is asked when the host launches, and the fight starts once all of them
    /// have drawn or gone without. Only the host can call the launch off.
    /// </summary>
    public sealed class MechFortuneTeller : MonoBehaviour
    {
        public MechLobby lobby;

        [Header("The question")]
        public GameObject question;
        public Button drawButton;
        public Button withoutButton;
        public Button cancelButton;

        [Header("The drawing")]
        public GameObject stage;
        [Tooltip("Covers the screen behind the drawing. A click on it skips to the slip.")]
        public Button skipArea;
        public Image dim;
        public Image glow;
        public RectTransform cylinder;
        public RectTransform stick;
        [Tooltip("The point the slip hangs from: it swings about this.")]
        public RectTransform slipPivot;
        public Image slip;
        public Sprite upperSlip;
        public Sprite lowerSlip;
        public CanvasGroup result;
        public TMP_Text resultTitle;
        public TMP_Text resultEffect;
        public TMP_Text resultDetail;
        public Button launchButton;
        public TMP_Text skipHint;

        [Header("Sound")]
        public AudioSource audioSource;
        public AudioClip rattleSound;
        public AudioClip stickSound;
        public AudioClip upperSound;
        public AudioClip lowerSound;

        // The drawing's timeline, in seconds from its start.
        public const float RiseEnd = 0.35f;
        public const float ShakeEnd = 1.85f;
        public const float StickEnd = 2.4f;
        public const float SlipStart = 2.3f;
        public const float SlipLands = 2.75f;
        public const float RevealStart = 3.35f;
        public const float Length = 3.9f;

        /// <summary>The question or the drawing is on the screen, and keys go to it rather than the lobby.</summary>
        public bool IsOpen => (question != null && question.activeSelf) || (stage != null && stage.activeSelf);
        public bool Asking => question != null && question.activeSelf;
        public bool Drawing => stage != null && stage.activeSelf && !Revealed;
        /// <summary>The slip is on show, with what it does and the way into the battle.</summary>
        public bool Revealed { get; private set; }
        /// <summary>The slip drawn, once the drawing has started. None before.</summary>
        public Fortune Result { get; private set; }
        /// <summary>Seconds since the drawing started.</summary>
        public float Elapsed { get; private set; }

        public event Action<Fortune> Drawn;

        Vector2 _cylinderHome, _stickHome, _slipHome;
        readonly System.Collections.Generic.List<GameObject> _steppedAside = new System.Collections.Generic.List<GameObject>();
        Color _glowColour;
        bool _stickFlown, _slipSounded;

        void Awake()
        {
            if (drawButton != null) drawButton.onClick.AddListener(Draw);
            if (withoutButton != null) withoutButton.onClick.AddListener(LaunchWithout);
            if (cancelButton != null) cancelButton.onClick.AddListener(Close);
            if (skipArea != null) skipArea.onClick.AddListener(Skip);
            if (launchButton != null) launchButton.onClick.AddListener(Launch);

            if (cylinder != null) _cylinderHome = cylinder.anchoredPosition;
            if (stick != null) _stickHome = stick.anchoredPosition;
            if (slipPivot != null) _slipHome = slipPivot.anchoredPosition;
            if (question != null) question.SetActive(false);
            if (stage != null) stage.SetActive(false);
        }

        /// <summary>Asked in an online room, where the fight starts for everybody at once.</summary>
        public bool Online { get; private set; }

        /// <summary>Asks whether to draw a slip before the battle.</summary>
        public void Ask() => Ask(false, true);

        /// <summary>
        /// Asks whether to draw a slip before the battle. Online, only the host, who launched, can call it off.
        /// </summary>
        public void Ask(bool online, bool canCancel)
        {
            if (IsOpen) return;
            Online = online;
            Revealed = false;
            Result = Fortune.None;
            if (cancelButton != null) cancelButton.gameObject.SetActive(canCancel);
            question.SetActive(true);
        }

        /// <summary>
        /// Puts the question away: the pilot stays on the teams page. Online the host calls the launch off for
        /// everybody; the others cannot.
        /// </summary>
        public void Close()
        {
            if (!Asking) return;
            if (Online)
            {
                if (!MechNet.IsHost) return;
                MechNet.Instance.CancelLaunch();
            }

            question.SetActive(false);
        }

        /// <summary>
        /// Takes the question or the drawing off the screen without going anywhere: online, once the pilot is
        /// done with their slip, or when the launch is called off.
        /// </summary>
        public void Dismiss()
        {
            if (question != null) question.SetActive(false);
            if (stage != null && stage.activeSelf)
            {
                stage.SetActive(false);
                if (audioSource != null) audioSource.Stop();
                // The rest of the lobby's screen comes back as it was.
                foreach (GameObject part in _steppedAside)
                    if (part != null) part.SetActive(true);
                _steppedAside.Clear();
            }

            Online = false;
        }

        /// <summary>Goes into the battle as the mech is, without a slip.</summary>
        public void LaunchWithout()
        {
            if (!Asking) return;
            question.SetActive(false);
            MechSession.Fortune = Fortune.None;
            lobby.Launch();
        }

        /// <summary>Draws a slip and plays the drawing.</summary>
        public void Draw()
        {
            if (!Asking) return;
            question.SetActive(false);
            Result = MechFortunes.Draw();
            Revealed = false;
            Elapsed = 0f;
            _stickFlown = _slipSounded = false;

            slip.sprite = Result == Fortune.Upper ? upperSlip : lowerSlip;
            _glowColour = Result == Fortune.Upper ? new Color(1f, 0.72f, 0.28f, 0.6f) : new Color(0.5f, 0.62f, 0.85f, 0.45f);
            Color colour = MechFortunes.Colour(Result);
            resultTitle.text = MechText.T(MechFortunes.Name(Result));
            resultTitle.color = colour;
            resultEffect.text = MechText.T(MechFortunes.Effect(Result));
            resultEffect.color = colour;
            resultDetail.text = MechText.T(Result == Fortune.Upper
                ? "Armour, damage, speed and thrusters are 10% higher for this battle."
                : "Armour, damage, speed and thrusters are 10% lower for this battle.");

            // The drawing is a scene of its own: the rest of the lobby's screen steps aside for it.
            _steppedAside.Clear();
            if (lobby != null)
                foreach (Transform part in lobby.transform)
                    if (part != transform && part.gameObject.activeSelf)
                    {
                        _steppedAside.Add(part.gameObject);
                        part.gameObject.SetActive(false);
                    }
            stage.SetActive(true);
            Play(rattleSound);
            Pose(0f);
            Drawn?.Invoke(Result);
        }

        /// <summary>Jumps to the end of the drawing, with the slip on show.</summary>
        public void Skip()
        {
            if (!Drawing) return;
            if (!_slipSounded) Reveal();
            Elapsed = Length;
            Pose(Elapsed);
        }

        /// <summary>Goes into the battle with the slip drawn.</summary>
        public void Launch()
        {
            if (!Revealed) return;
            MechSession.Fortune = Result;
            lobby.Launch();
        }

        void Update()
        {
            Keyboard keys = Keyboard.current;
            bool enter = keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame);
            bool escape = keys != null && keys.escapeKey.wasPressedThisFrame;
            bool space = keys != null && keys.spaceKey.wasPressedThisFrame;

            if (Asking)
            {
                // Enter draws, the way the button that stands out says; Esc puts the question away.
                if (enter) Draw();
                else if (escape) Close();
                return;
            }

            if (stage == null || !stage.activeSelf) return;
            if (!Revealed)
            {
                if (enter || space) { Skip(); return; }
                Elapsed += Time.unscaledDeltaTime;
                if (!_stickFlown && Elapsed >= ShakeEnd)
                {
                    _stickFlown = true;
                    Play(stickSound);
                }
                if (!_slipSounded && Elapsed >= SlipLands) Reveal();
                Pose(Elapsed);
            }
            else
            {
                // The slip keeps settling and the glow keeps breathing.
                Elapsed += Time.unscaledDeltaTime;
                Pose(Elapsed);
                if (enter) Launch();
            }
        }

        void Reveal()
        {
            _slipSounded = true;
            Play(Result == Fortune.Upper ? upperSound : lowerSound);
        }

        void Play(AudioClip clip)
        {
            if (audioSource == null || clip == null) return;
            audioSource.Stop();
            audioSource.clip = clip;
            audioSource.Play();
        }

        /// <summary>Puts every piece of the drawing where it is at a time on the timeline.</summary>
        void Pose(float t)
        {
            // The lobby fades almost to black: the drawing is a scene of its own.
            dim.color = new Color(0.02f, 0.015f, 0.01f, 0.95f * Mathf.Clamp01(t / RiseEnd));

            // The cylinder rises into view, is shaken harder and harder, settles, and sinks away.
            float rise = EaseOut(Mathf.Clamp01(t / RiseEnd));
            float sink = EaseIn(Mathf.Clamp01((t - (StickEnd - 0.2f)) / 0.45f));
            float shakeT = Mathf.Clamp01((t - RiseEnd) / (ShakeEnd - RiseEnd));
            float shaking = t > RiseEnd && t < ShakeEnd + 0.15f ? 1f : 0f;
            float amplitude = Mathf.Lerp(4f, 15f, shakeT) * shaking * (t > ShakeEnd ? 1f - (t - ShakeEnd) / 0.15f : 1f);
            float frequency = Mathf.Lerp(13f, 26f, shakeT);
            float swing = Mathf.Sin((t - RiseEnd) * frequency) * amplitude;
            cylinder.anchoredPosition = _cylinderHome + new Vector2(swing * 1.6f,
                Mathf.Lerp(-700f, 0f, rise) - 900f * sink + Mathf.Abs(Mathf.Sin((t - RiseEnd) * frequency)) * 10f * shaking);
            cylinder.localEulerAngles = new Vector3(0f, 0f, swing);
            SetAlpha(cylinder, 1f - sink);

            // One stick leaps out of the cylinder, turning over, and is gone.
            float fly = Mathf.Clamp01((t - ShakeEnd) / (StickEnd - ShakeEnd));
            stick.gameObject.SetActive(t >= ShakeEnd && fly < 1f);
            if (stick.gameObject.activeSelf)
            {
                float up = EaseOut(fly);
                stick.anchoredPosition = _stickHome + new Vector2(40f * fly, 760f * up);
                stick.localEulerAngles = new Vector3(0f, 0f, -200f * fly);
                SetAlpha(stick, 1f - Mathf.Clamp01((fly - 0.6f) / 0.4f));
            }

            // The slip drops in on its cord and swings to rest.
            bool hanging = t >= SlipStart;
            slipPivot.gameObject.SetActive(hanging);
            if (hanging)
            {
                float drop = Mathf.Clamp01((t - SlipStart) / (SlipLands - SlipStart));
                slipPivot.anchoredPosition = _slipHome + new Vector2(0f, 1100f * (1f - EaseOutBack(drop)));
                float since = Mathf.Max(0f, t - SlipLands);
                float angle = 16f * Mathf.Exp(-1.7f * since) * Mathf.Sin(since * 5.2f + 0.4f) +
                              (drop < 1f ? 6f * (1f - drop) : 0f);
                slipPivot.localEulerAngles = new Vector3(0f, 0f, angle);
            }

            // A glow blooms behind the slip as it lands, and breathes after.
            float bloom = Mathf.Clamp01((t - SlipLands + 0.1f) / 0.5f);
            float breath = 1f + 0.04f * Mathf.Sin(t * 2.4f);
            glow.color = new Color(_glowColour.r, _glowColour.g, _glowColour.b, _glowColour.a * EaseOut(bloom));
            glow.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, EaseOut(bloom)) * breath;

            // What it means, and the way on.
            float reveal = Mathf.Clamp01((t - RevealStart) / (Length - RevealStart));
            result.alpha = reveal;
            result.interactable = result.blocksRaycasts = reveal >= 1f;
            if (reveal >= 1f && !Revealed) Revealed = true;
            skipHint.gameObject.SetActive(t < RevealStart);
        }

        static void SetAlpha(RectTransform rect, float alpha)
        {
            var image = rect.GetComponent<Image>();
            if (image != null) image.color = new Color(1f, 1f, 1f, alpha);
        }

        static float EaseOut(float x) => 1f - (1f - x) * (1f - x);
        static float EaseIn(float x) => x * x;

        static float EaseOutBack(float x)
        {
            const float c1 = 1.5f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }
    }
}
