using System;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// How the hangar opens on the main screen. The bay doors part to the left and right, the mech rides up
    /// from below the deck on its lift, and the maintenance gantries around it pull away. After that the
    /// screen's controls come up. It plays once a run of the game: coming back from a battle the bay is
    /// already open. A click or a key cuts it short.
    /// </summary>
    public sealed class MechHangarIntro : MonoBehaviour
    {
        [Header("Doors")]
        public Transform doorLeft;
        public Transform doorRight;
        [Tooltip("How far each door slides to its side.")]
        public float doorTravel = 4.2f;
        public float doorDelay = 0.5f;
        public float doorSeconds = 1.6f;

        [Header("Lift")]
        [Tooltip("The platform the mech stands on. It ends up where the scene has it.")]
        public Transform lift;
        [Tooltip("How far below the deck the ride starts.")]
        public float liftDepth = 3.4f;
        public float liftDelay = 1.3f;
        public float liftSeconds = 2.4f;

        [Header("Gantries")]
        [Tooltip("The frames that hold the mech on its way up.")]
        public Transform[] gantries = Array.Empty<Transform>();
        [Tooltip("Where each frame goes when it lets go, from where the scene has it.")]
        public Vector3[] gantryRetreat = Array.Empty<Vector3>();
        public float gantrySeconds = 1.1f;

        [Header("Screen")]
        [Tooltip("Everything on the screen that waits for the bay to open.")]
        public CanvasGroup screen;
        public float screenSeconds = 0.5f;

        /// <summary>The bay has been opened in this run of the game, so it is not opened again.</summary>
        public static bool Seen { get; set; }

        /// <summary>The bay is open, the mech is up and the screen can be used.</summary>
        public bool IsDone { get; private set; }
        /// <summary>Seconds into the opening.</summary>
        public float Elapsed { get; private set; }
        /// <summary>The opening is over.</summary>
        public event Action Done;

        Vector3 _doorLeftShut, _doorRightShut, _liftUp;
        Vector3[] _gantryHeld;

        float GantryStart => liftDelay + liftSeconds;
        float ScreenStart => GantryStart + gantrySeconds * 0.6f;
        /// <summary>How long the whole opening takes.</summary>
        public float Length => Mathf.Max(doorDelay + doorSeconds, ScreenStart + screenSeconds, GantryStart + gantrySeconds);

        void Awake()
        {
            if (doorLeft != null) _doorLeftShut = doorLeft.localPosition;
            if (doorRight != null) _doorRightShut = doorRight.localPosition;
            if (lift != null) _liftUp = lift.localPosition;
            _gantryHeld = new Vector3[gantries.Length];
            for (int i = 0; i < gantries.Length; i++)
                if (gantries[i] != null) _gantryHeld[i] = gantries[i].localPosition;

            if (Seen) Skip();
            else Show(0f);
        }

        void Update()
        {
            if (IsDone) return;
            Elapsed += Time.deltaTime;
            if (Elapsed >= Length) Skip();
            else Show(Elapsed);
        }

        /// <summary>Jumps to the end: doors open, mech up, gantries away, screen up.</summary>
        public void Skip()
        {
            if (IsDone) return;
            Elapsed = Length;
            Show(Length);
            IsDone = true;
            Seen = true;
            Done?.Invoke();
        }

        /// <summary>Puts everything where it is at a moment of the opening.</summary>
        void Show(float time)
        {
            // Heavy things: they start slowly and settle slowly.
            float doors = Ease((time - doorDelay) / doorSeconds);
            if (doorLeft != null) doorLeft.localPosition = _doorLeftShut + Vector3.left * (doorTravel * doors);
            if (doorRight != null) doorRight.localPosition = _doorRightShut + Vector3.right * (doorTravel * doors);

            // The lift runs at a steady pace and brakes into the deck.
            float ride = Mathf.Clamp01((time - liftDelay) / liftSeconds);
            ride = 1f - (1f - ride) * (1f - ride);
            if (lift != null) lift.localPosition = _liftUp + Vector3.down * (liftDepth * (1f - ride));

            float away = Ease((time - GantryStart) / gantrySeconds);
            for (int i = 0; i < gantries.Length; i++)
            {
                if (gantries[i] == null) continue;
                Vector3 retreat = i < gantryRetreat.Length ? gantryRetreat[i] : Vector3.zero;
                gantries[i].localPosition = _gantryHeld[i] + retreat * away;
            }

            if (screen != null)
            {
                float shown = Mathf.Clamp01((time - ScreenStart) / Mathf.Max(0.01f, screenSeconds));
                screen.alpha = shown;
                screen.interactable = screen.blocksRaycasts = shown >= 1f;
            }
        }

        static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
    }
}
