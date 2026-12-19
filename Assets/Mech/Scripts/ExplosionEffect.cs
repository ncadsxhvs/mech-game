using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Explosion made of a white-hot core, a fireball of several lobes that cools from yellow to deep red, a
    /// ground-hugging shockwave, flying debris, rising smoke and a flash of light. Plays once, shakes the camera of anyone close, then removes itself.
    /// </summary>
    public sealed class ExplosionEffect : MonoBehaviour
    {
        [Tooltip("Seconds until the last smoke is gone.")]
        public float lifetime = 1f;
        [Tooltip("How far the fireball reaches from the middle.")]
        public float radius = 3f;

        [Header("Parts")]
        public Renderer core;
        [Tooltip("Lobes of the fireball. They burst out in different directions a moment apart.")]
        public Renderer[] fireballs;
        public Color fireHot = new Color(1f, 0.85f, 0.4f);
        public Color fireCool = new Color(0.85f, 0.16f, 0.02f);
        public Renderer shockwave;
        public Renderer[] debris;
        public Renderer[] smoke;
        public Light flash;
        public float flashIntensity = 40f;
        public float debrisSpeed = 12f;
        public float debrisGravity = 14f;

        [Header("Sound")]
        [Tooltip("Heard where the explosion goes off. It outlasts the effect itself.")]
        public AudioClip sound;
        [Range(0f, 1f)] public float volume = 1f;

        [Header("Camera shake")]
        public float shake = 0.5f;
        [Tooltip("The shake fades to nothing at this distance from the camera.")]
        public float shakeRange = 40f;
        public float shakeSeconds = 0.35f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        // Fractions of the lifetime at which each part is at its fullest and is gone.
        const float CoreGrown = 0.1f, CoreGone = 0.3f;
        const float FireGrown = 0.35f, FireGone = 0.6f, FireStagger = 0.03f;
        const float WaveGone = 0.45f;
        const float DebrisGone = 0.8f;

        MaterialPropertyBlock _block;
        Vector3[] _debrisDirections;
        Vector3[] _debrisSpin;
        Vector3[] _smokeOffsets;
        Vector3[] _fireOffsets;
        float _age;

        void Awake()
        {
            _block = new MaterialPropertyBlock();

            // Spread evenly over the upper half so no two explosions need a random seed to look full.
            const float GoldenAngle = 2.399963f;
            _debrisDirections = new Vector3[debris != null ? debris.Length : 0];
            _debrisSpin = new Vector3[_debrisDirections.Length];
            for (int i = 0; i < _debrisDirections.Length; i++)
            {
                float up = Mathf.Lerp(0.15f, 0.95f, (i + 0.5f) / _debrisDirections.Length);
                float flat = Mathf.Sqrt(1f - up * up);
                float turn = i * GoldenAngle;
                _debrisDirections[i] = new Vector3(Mathf.Cos(turn) * flat, up, Mathf.Sin(turn) * flat);
                _debrisSpin[i] = new Vector3(Mathf.Sin(turn * 3f), Mathf.Cos(turn * 5f), Mathf.Sin(turn * 7f)) * 720f;
            }

            // The first lobe sits in the middle, the others lean out and up around it.
            _fireOffsets = new Vector3[fireballs != null ? fireballs.Length : 0];
            for (int i = 1; i < _fireOffsets.Length; i++)
            {
                float turn = i * GoldenAngle;
                float up = 0.15f + 0.5f * ((i * 3) % 4) / 3f;
                _fireOffsets[i] = new Vector3(Mathf.Cos(turn), up, Mathf.Sin(turn)) * 0.42f;
            }

            _smokeOffsets = new Vector3[smoke != null ? smoke.Length : 0];
            for (int i = 0; i < _smokeOffsets.Length; i++)
            {
                float turn = i * GoldenAngle;
                _smokeOffsets[i] = new Vector3(Mathf.Cos(turn), 0.3f + 0.25f * i, Mathf.Sin(turn)) * 0.35f;
            }
        }

        void OnEnable()
        {
            _age = 0f;
            Pose(0f);
            ShakeCamera();
            MechAudio.PlayAt(sound, transform.position, volume);
        }

        void Update()
        {
            _age += Time.deltaTime;
            if (_age >= lifetime)
            {
                Destroy(gameObject);
                return;
            }

            Pose(lifetime > 0f ? _age / lifetime : 1f);
        }

        void ShakeCamera()
        {
            Camera viewer = Camera.main;
            if (viewer == null || shake <= 0f || !viewer.TryGetComponent(out MechCamera rig)) return;
            float distance = Vector3.Distance(viewer.transform.position, transform.position);
            float strength = shake * Mathf.Clamp01(1f - distance / Mathf.Max(0.01f, shakeRange));
            if (strength > 0.01f) rig.Shake(strength, shakeSeconds);
        }

        /// <param name="t">0 at the moment of the blast, 1 when everything is gone.</param>
        void Pose(float t)
        {
            float diameter = radius * 2f;

            if (core != null)
            {
                core.transform.localScale = Vector3.one * (diameter * 0.55f * EaseOut(t / CoreGrown));
                Fade(core, 1f - Mathf.InverseLerp(CoreGrown, CoreGone, t));
            }

            for (int i = 0; i < _fireOffsets.Length; i++)
            {
                if (fireballs[i] == null) continue;
                // Each lobe starts a moment after the one before, swells, and cools as it thins out.
                float burn = Mathf.Clamp01((t - FireStagger * i) / (FireGone - FireStagger * i));
                float grown = EaseOut(burn * FireGone / FireGrown);
                Transform lobe = fireballs[i].transform;
                lobe.localPosition = _fireOffsets[i] * (radius * grown);
                lobe.localScale = Vector3.one * (diameter * (i == 0 ? 0.75f : 0.6f) * grown);
                Color colour = Color.Lerp(fireHot, fireCool, Mathf.InverseLerp(0.1f, 0.75f, burn));
                colour.a = fireballs[i].sharedMaterial.GetColor(BaseColor).a;
                Fade(fireballs[i], colour, 1f - Mathf.InverseLerp(0.35f, 1f, burn));
            }

            if (shockwave != null)
            {
                float wave = EaseOut(t / WaveGone);
                float width = diameter * 2.2f * wave;
                shockwave.transform.localScale = new Vector3(width, radius * 0.12f * (1f - wave), width);
                Fade(shockwave, 1f - wave);
            }

            float seconds = t * lifetime;
            for (int i = 0; i < _debrisDirections.Length; i++)
            {
                if (debris[i] == null) continue;
                Transform piece = debris[i].transform;
                // Pieces further down the list fly a little slower so they do not form a shell.
                float speed = debrisSpeed * (0.6f + 0.4f * ((i * 7) % 5) / 4f);
                piece.localPosition = _debrisDirections[i] * (speed * seconds) +
                                      Vector3.down * (0.5f * debrisGravity * seconds * seconds);
                piece.localRotation = Quaternion.Euler(_debrisSpin[i] * seconds);
                piece.localScale = Vector3.one * (radius * 0.09f * (1f - Mathf.Clamp01(t / DebrisGone)));
            }

            for (int i = 0; i < _smokeOffsets.Length; i++)
            {
                if (smoke[i] == null) continue;
                // Each puff starts a little later than the one before and drifts up as it swells.
                float puff = Mathf.Clamp01((t - 0.08f * i) / (1f - 0.08f * i));
                Transform cloud = smoke[i].transform;
                cloud.localPosition = _smokeOffsets[i] * (radius * (0.6f + puff)) + Vector3.up * (radius * 0.9f * puff);
                cloud.localScale = Vector3.one * (diameter * Mathf.Lerp(0.25f, 0.6f, EaseOut(puff)));
                Fade(smoke[i], Mathf.Min(Mathf.InverseLerp(0.1f, 0.3f, puff), 1f - Mathf.InverseLerp(0.45f, 1f, puff)));
            }

            if (flash != null)
            {
                float glow = 1f - Mathf.Clamp01(t / FireGone);
                flash.intensity = flashIntensity * glow * glow;
            }
        }

        /// <summary>Sets the opacity of a part without touching the material it shares with every other explosion.</summary>
        void Fade(Renderer part, float alpha) => Fade(part, part.sharedMaterial.GetColor(BaseColor), alpha);

        /// <summary>Shows a part in a colour of its own at the given share of that colour's opacity.</summary>
        void Fade(Renderer part, Color colour, float alpha)
        {
            alpha = Mathf.Clamp01(alpha);
            if (part.enabled != alpha > 0f) part.enabled = alpha > 0f;
            if (alpha <= 0f) return;
            colour.a *= alpha;
            _block.SetColor(BaseColor, colour);
            part.SetPropertyBlock(_block);
        }

        /// <summary>Fast at first, settling at 1.</summary>
        static float EaseOut(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }
    }
}
