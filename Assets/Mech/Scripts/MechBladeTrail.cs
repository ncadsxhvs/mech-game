using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// The streak a sword leaves in the air: a ribbon that spans the beam from hilt to tip and follows where it
    /// has just been, fading out behind it. <see cref="MechRigAnimator"/> feeds it the blade once a frame, after
    /// the arm has been posed. Purely visual.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class MechBladeTrail : MonoBehaviour
    {
        [Tooltip("Seconds a stretch of the streak stays in the air.")]
        public float seconds = 0.16f;
        [Tooltip("How strong the streak is where it is newest, at the tip of the blade.")]
        [Range(0f, 1f)] public float strength = 0.7f;
        [Tooltip("Steps the streak is rounded with between two frames. A fast cut turns far in one frame.")]
        [Range(1, 8)] public int smoothing = 4;

        /// <summary>How many moments of the blade the streak is made of right now.</summary>
        public int Count => _samples.Count;

        struct Sample
        {
            public Vector3 hilt, tip;
            public float at;
            public Color color;
            /// <summary>The blade was not being followed just before this moment, so nothing joins the two.</summary>
            public bool first;
        }

        readonly List<Sample> _samples = new List<Sample>();
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Color> _colors = new List<Color>();
        readonly List<int> _triangles = new List<int>();
        Mesh _mesh;
        MeshRenderer _renderer;
        bool _following;

        void Awake()
        {
            _mesh = new Mesh { name = "BladeTrail" };
            _mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = GetComponent<MeshRenderer>();
            _renderer.enabled = false;
        }

        void OnDisable()
        {
            _samples.Clear();
            _following = false;
            if (_mesh != null) _mesh.Clear();
            if (_renderer != null) _renderer.enabled = false;
        }

        void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }

        /// <summary>
        /// Tells the streak where the blade is this frame, in world space. While it is not cutting the streak
        /// stops following it, and what is in the air fades away.
        /// </summary>
        public void Follow(bool cutting, Vector3 hilt, Vector3 tip, Color color)
        {
            float now = Time.time;
            _samples.RemoveAll(sample => now - sample.at >= seconds);
            if (cutting)
                _samples.Add(new Sample { hilt = hilt, tip = tip, at = now, color = color, first = !_following });
            _following = cutting;
            Rebuild(now);
        }

        void Rebuild(float now)
        {
            _vertices.Clear();
            _colors.Clear();
            _triangles.Clear();

            for (int i = 1; i < _samples.Count; i++)
            {
                Sample from = _samples[i - 1], to = _samples[i];
                if (to.first) continue;

                Vector3 fromBlade = from.tip - from.hilt, toBlade = to.tip - to.hilt;
                float fromLength = fromBlade.magnitude, toLength = toBlade.magnitude;
                if (fromLength < 0.001f || toLength < 0.001f) continue;

                for (int step = 0; step < smoothing; step++)
                {
                    int start = _vertices.Count;
                    for (int end = 0; end < 2; end++)
                    {
                        // The blade turns between two frames, so the points between them lie on the turn and
                        // not on the straight line from one tip to the next.
                        float t = (step + end) / (float)smoothing;
                        Vector3 hilt = Vector3.Lerp(from.hilt, to.hilt, t);
                        Vector3 blade = Vector3.Slerp(fromBlade / fromLength, toBlade / toLength, t) *
                                        Mathf.Lerp(fromLength, toLength, t);
                        float age = now - Mathf.Lerp(from.at, to.at, t);
                        Color color = Color.Lerp(from.color, to.color, t);
                        color.a = strength * Mathf.Clamp01(1f - age / seconds);

                        // Strongest along the tip, gone at the hilt: the shape of a crescent.
                        _vertices.Add(transform.InverseTransformPoint(hilt + blade * 0.25f));
                        _colors.Add(new Color(color.r, color.g, color.b, 0f));
                        _vertices.Add(transform.InverseTransformPoint(hilt + blade));
                        _colors.Add(color);
                    }

                    _triangles.Add(start);
                    _triangles.Add(start + 1);
                    _triangles.Add(start + 2);
                    _triangles.Add(start + 2);
                    _triangles.Add(start + 1);
                    _triangles.Add(start + 3);
                }
            }

            _mesh.Clear();
            bool any = _triangles.Count > 0;
            if (_renderer.enabled != any) _renderer.enabled = any;
            if (!any) return;
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles, 0);
            _mesh.RecalculateBounds();
        }
    }
}
