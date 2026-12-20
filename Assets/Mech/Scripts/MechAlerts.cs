using TMPro;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Warnings right above the aim point, where the pilot is looking: armour nearly gone, thrusters
    /// overheated, the gun reloading, and the special move becoming ready. The most urgent ones are shown,
    /// as many as there are lines.
    /// </summary>
    public sealed class MechAlerts : MonoBehaviour
    {
        /// <summary>What an alert is about, most urgent first.</summary>
        public enum Kind
        {
            None,
            LowArmour,
            Overheat,
            Reloading,
            SpecialReady,
        }

        [Header("Sources")]
        public Damageable player;
        public MechRespawn respawn;
        public MechController controller;
        public MechWeapons weapons;
        public MechSpecial special;

        [Header("Screen")]
        [Tooltip("The lines, nearest the aim point first.")]
        public TMP_Text[] lines = System.Array.Empty<TMP_Text>();
        [Tooltip("The reload bar and its backing. Shown while the gun in hand reloads.")]
        public GameObject reloadBar;
        [Tooltip("Its right anchor is how far the reload has come.")]
        public RectTransform reloadFill;

        [Tooltip("The armour warning comes up at this share of the full armour.")]
        public float lowArmourFraction = 0.25f;
        [Tooltip("Seconds the special move is announced for once its gauge fills.")]
        public float specialReadySeconds = 3f;
        public Color lowArmourColor = new Color(1f, 0.35f, 0.3f);
        public Color overheatColor = new Color(1f, 0.6f, 0.2f);
        public Color reloadColor = Color.white;
        public Color specialColor = new Color(1f, 0.8f, 0.25f);

        /// <summary>What each line shows right now, nearest the aim point first.</summary>
        public Kind[] Shown { get; private set; } = System.Array.Empty<Kind>();

        bool _specialWasReady;
        float _specialReadyAt = float.NegativeInfinity;
        bool _stale = true;

        void OnEnable()
        {
            MechSettings.Changed += Forget;
            // A gauge that is already full when the HUD comes up is not news.
            _specialWasReady = special != null && special.IsReady;
        }

        void OnDisable() => MechSettings.Changed -= Forget;

        /// <summary>The language or a key may have changed, so the lines are written again.</summary>
        void Forget() => _stale = true;

        void LateUpdate()
        {
            if (Shown.Length != lines.Length)
            {
                Shown = new Kind[lines.Length];
                _stale = true;
            }

            bool ready = special != null && special.IsReady;
            if (ready && !_specialWasReady) _specialReadyAt = Time.time;
            _specialWasReady = ready;

            bool alive = player != null && player.IsAlive && (respawn == null || !respawn.IsDown);
            WeaponSlot weapon = weapons != null ? weapons.Selected : null;
            bool reloading = alive && weapon != null && weapon.IsGun && weapon.IsReloading;

            int used = 0;
            if (alive)
            {
                if (player.Health01 <= lowArmourFraction) Put(ref used, Kind.LowArmour);
                if (controller != null && controller.Overheated) Put(ref used, Kind.Overheat);
                if (reloading) Put(ref used, Kind.Reloading);
                if (ready && Time.time - _specialReadyAt < specialReadySeconds) Put(ref used, Kind.SpecialReady);
            }

            for (int i = used; i < lines.Length; i++) Set(i, Kind.None);
            _stale = false;

            if (reloadBar != null && reloadBar.activeSelf != reloading) reloadBar.SetActive(reloading);
            if (reloading && reloadFill != null)
            {
                Vector2 max = reloadFill.anchorMax;
                max.x = Mathf.Clamp01(weapon.ReloadProgress01);
                reloadFill.anchorMax = max;
            }

            // The armour warning blinks, the rest stand still.
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i] == null || Shown[i] != Kind.LowArmour) continue;
                Color color = lowArmourColor;
                color.a = Mathf.Lerp(0.35f, 1f, Mathf.PingPong(Time.unscaledTime * 3f, 1f));
                lines[i].color = color;
            }
        }

        void Put(ref int used, Kind kind)
        {
            if (used >= lines.Length) return;
            Set(used, kind);
            used++;
        }

        void Set(int index, Kind kind)
        {
            TMP_Text line = lines[index];
            if (line == null) return;
            bool shown = kind != Kind.None;
            if (line.gameObject.activeSelf != shown) line.gameObject.SetActive(shown);
            if (Shown[index] == kind && !_stale) return;
            Shown[index] = kind;
            if (!shown) return;

            switch (kind)
            {
                case Kind.LowArmour:
                    line.text = MechText.T("LOW ARMOR");
                    line.color = lowArmourColor;
                    break;
                case Kind.Overheat:
                    line.text = MechText.T("OVERHEAT");
                    line.color = overheatColor;
                    break;
                case Kind.Reloading:
                    line.text = MechText.T("RELOADING");
                    line.color = reloadColor;
                    break;
                default:
                    line.text = MechText.F("SP READY - {0}", MechKeys.Label(MechKey.Special));
                    line.color = specialColor;
                    break;
            }
        }
    }
}
