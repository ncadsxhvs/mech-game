using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Swings a cape hung on a grid of joints: columns across the back, each a chain from the shoulders down. Every
    /// joint below the shoulders is a point that keeps its momentum, is slowed by the air and springs back
    /// toward where the cape hangs at rest, so the cape trails behind a mech that runs, lifts when it drops, swings
    /// round when it turns, hangs down when it leans and settles when it stops. The points keep their spacing down each chain
    /// and across, stay out of the body, the limbs and what the body carries on its back, and the joints are then
    /// turned to lie through them. A caped body keeps its spare weapons out of sight under the cape, see
    /// <see cref="MechBodyEntry.caped"/>. Purely visual: nothing in gameplay reads it.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class MechCape : MonoBehaviour
    {
        [Tooltip("The body that wears the cape. The cape only moves while it is shown.")]
        public GameObject body;
        public Transform chest;
        [Tooltip("The cape joints, column by column, each column from the shoulders down.")]
        public Transform[] joints = System.Array.Empty<Transform>();
        public int columns = 5;
        public int rows = 4;

        [Header("Body")]
        [Tooltip("Each capsule the cape stays out of runs from one joint to another.")]
        public Transform[] capsuleFrom = System.Array.Empty<Transform>();
        public Transform[] capsuleTo = System.Array.Empty<Transform>();
        public float[] capsuleRadius = System.Array.Empty<float>();
        [Tooltip("Something the body carries on its back under the cape, like Reaper's scythe, while it is shown.")]
        public GameObject underneath;
        [Tooltip("How far back that reaches, in the chest's space.")]
        public float underneathDepth;
        [Tooltip("How much room the cape leaves over what is on the back, in metres.")]
        public float clearance = 0.03f;

        [Header("Feel")]
        [Tooltip("Pulls the cape straight down when the body leans. Upright, the cape at rest already hangs.")]
        public float gravity = 9.8f;
        [Tooltip("How much the air slows a point, per second: what makes the cape trail behind a moving mech.")]
        public float drag = 0.6f;
        [Tooltip("The most the air pushes, as a share of gravity: at a dash the cape streams out, never above the " +
                 "shoulders.")]
        public float dragLimit = 0.8f;
        [Tooltip("How stiffly the shoulders, then the hem, spring back to the cape at rest, in swings per second " +
                 "times two pi.")]
        public float springTop = 6.5f;
        public float springHem = 3.6f;
        [Tooltip("How quickly a swing dies away: 1 settles without swinging back, lower swings to and fro.")]
        [Range(0f, 1f)] public float settle = 0.5f;
        [Tooltip("How far the hem ripples when the mech moves fast, in metres.")]
        public float flutter = 0.035f;
        [Tooltip("A mech that moves further than this in a frame was put somewhere: the cape hangs at rest there.")]
        public float jumpReset = 3f;

        const float Step = 1f / 120f;
        const int Passes = 3;

        Vector3[] _points, _before, _targets, _lastTargets;
        float[] _lengths, _spacing;
        Vector3[] _tips;
        Quaternion[] _rest;
        Vector3 _lastChest;
        bool _ready;

        /// <summary>The cape's points, column by column, each from the shoulders to the hem. For tests.</summary>
        public Vector3[] Points => _points;

        /// <summary>The point at a column and a row, row 0 at the shoulders and row <see cref="rows"/> at the hem.</summary>
        public Vector3 Point(int column, int row) => _points[column * (rows + 1) + row];

        /// <summary>Where that point would be if the cape hung at rest.</summary>
        public Vector3 RestPoint(int column, int row) => _targets[column * (rows + 1) + row];

        public bool Moving => _ready;

        int Count => columns * (rows + 1);

        void Awake()
        {
            if (joints.Length != columns * rows) { enabled = false; return; }
            _rest = new Quaternion[joints.Length];
            _tips = new Vector3[columns];
            for (int i = 0; i < joints.Length; i++) _rest[i] = joints[i].localRotation;
            // The last joint of a column reaches as far again below it as it hangs below the joint above.
            for (int c = 0; c < columns; c++) _tips[c] = joints[c * rows + rows - 1].localPosition;
            _points = new Vector3[Count];
            _before = new Vector3[Count];
            _targets = new Vector3[Count];
            _lastTargets = new Vector3[Count];
            _lengths = new float[Count];
            _spacing = new float[Count];
        }

        void OnDisable() => _ready = false;

        /// <summary>Hangs the cape at rest where it is, as after the mech was put somewhere new.</summary>
        public void Settle() => _ready = false;

        void LateUpdate()
        {
            if (_points == null || chest == null) return;
            if (body != null && !body.activeInHierarchy) { _ready = false; return; }

            // Where the cape would hang now: the joints at rest under a chest the animation has posed.
            for (int i = 0; i < joints.Length; i++) joints[i].localRotation = _rest[i];
            ReadTargets();

            float dt = Time.deltaTime;
            if (!_ready || (chest.position - _lastChest).magnitude > jumpReset)
            {
                Rest();
                _ready = true;
            }
            else if (dt > 0f)
            {
                Simulate(Mathf.Min(dt, 1f / 20f));
            }

            _lastChest = chest.position;
            System.Array.Copy(_targets, _lastTargets, _targets.Length);
            Pose();
        }

        void ReadTargets()
        {
            for (int c = 0; c < columns; c++)
            {
                int first = c * (rows + 1);
                for (int r = 0; r < rows; r++) _targets[first + r] = joints[c * rows + r].position;
                Transform last = joints[c * rows + rows - 1];
                _targets[first + rows] = last.TransformPoint(_tips[c]);
            }
        }

        void Rest()
        {
            System.Array.Copy(_targets, _points, _targets.Length);
            System.Array.Copy(_targets, _before, _targets.Length);
            System.Array.Copy(_targets, _lastTargets, _targets.Length);
            for (int c = 0; c < columns; c++)
            for (int r = 0; r <= rows; r++)
            {
                int i = c * (rows + 1) + r;
                _lengths[i] = r == 0 ? 0f : Vector3.Distance(_targets[i], _targets[i - 1]);
                _spacing[i] = c == 0 ? 0f : Vector3.Distance(_targets[i], _targets[i - (rows + 1)]);
            }
        }

        void Simulate(float dt)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / Step));
            float h = dt / steps;
            float speed = (chest.position - _lastChest).magnitude / dt;
            float ripple = flutter * Mathf.Clamp01(speed / 12f);
            Vector3 across = chest.right;
            float limit = BackLimit();
            // The cape at rest is modelled hanging, so gravity only pulls by how far the chest leans off upright.
            Vector3 upright = chest.rotation * Quaternion.Inverse(transform.rotation) * Vector3.down;
            Vector3 lean = (Vector3.down - upright) * gravity;

            for (int s = 1; s <= steps; s++)
            {
                float k = (float)s / steps;
                for (int c = 0; c < columns; c++)
                for (int r = 0; r <= rows; r++)
                {
                    int i = c * (rows + 1) + r;
                    Vector3 target = Vector3.Lerp(_lastTargets[i], _targets[i], k);
                    if (r == 0)
                    {
                        // The top of each column is fastened to the shoulders.
                        _points[i] = target;
                        _before[i] = target;
                        continue;
                    }

                    float down = (float)r / rows;
                    if (ripple > 0f)
                        target += across * (ripple * down * Mathf.Sin(Time.time * 17f + c * 1.7f + r * 0.9f));
                    // Where the cape at rest is going, so a swing settles toward it rather than toward stillness.
                    Vector3 targetVelocity = (_targets[i] - _lastTargets[i]) / dt;

                    Vector3 now = _points[i];
                    Vector3 velocity = (now - _before[i]) / h;
                    float spring = Mathf.Lerp(springTop, springHem, down);
                    Vector3 air = Vector3.ClampMagnitude(velocity * -drag, dragLimit * gravity);
                    Vector3 pull = (target - now) * (spring * spring) -
                                   (velocity - targetVelocity) * (2f * settle * spring) +
                                   air + lean;
                    _before[i] = now;
                    _points[i] = now + velocity * h + pull * (h * h);
                }

                for (int pass = 0; pass < Passes; pass++) Constrain(limit);
            }
        }

        void Constrain(float limit)
        {
            for (int c = 0; c < columns; c++)
            for (int r = 1; r <= rows; r++)
            {
                int i = c * (rows + 1) + r;

                // Down: each point hangs its length below the one above.
                Vector3 above = _points[i - 1];
                Vector3 hang = _points[i] - above;
                float d = hang.magnitude;
                _points[i] = d > 1e-5f ? above + hang * (_lengths[i] / d) : above + Vector3.down * _lengths[i];

                // Across: each point keeps near its spacing from the one beside it, so the cape neither bunches
                // into a rope nor tears apart.
                if (c > 0)
                {
                    int j = i - (rows + 1);
                    Vector3 gap = _points[i] - _points[j];
                    float length = gap.magnitude;
                    float want = Mathf.Clamp(length, _spacing[i] * 0.7f, _spacing[i] * 1.08f);
                    if (length > 1e-5f && !Mathf.Approximately(want, length))
                    {
                        Vector3 move = gap * ((want - length) / length * 0.5f);
                        _points[i] += move;
                        _points[j] -= move;
                    }
                }
            }

            // Last, out of the body: a cape may stretch a little, but never passes through the mech, nor folds up
            // over the shoulders it hangs from.
            for (int c = 0; c < columns; c++)
            {
                float shoulder = chest.InverseTransformPoint(_points[c * (rows + 1)]).y - 0.05f;
                for (int r = 1; r <= rows; r++)
                {
                    ref Vector3 point = ref _points[c * (rows + 1) + r];
                    Vector3 local = chest.InverseTransformPoint(point);
                    if (local.y > shoulder)
                    {
                        local.y = shoulder;
                        point = chest.TransformPoint(local);
                    }
                    Collide(ref point, limit);
                }
            }
        }

        void Collide(ref Vector3 point, float limit)
        {
            for (int k = 0; k < capsuleFrom.Length; k++)
            {
                Transform from = capsuleFrom[k], to = capsuleTo[k];
                if (from == null || to == null) continue;
                Vector3 a = from.position, b = to.position;
                Vector3 ab = b - a;
                float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                Vector3 closest = a + ab * t;
                Vector3 out_ = point - closest;
                float radius = capsuleRadius[k];
                float d = out_.magnitude;
                if (d >= radius) continue;
                point = closest + (d > 1e-5f ? out_ / d : -chest.forward) * radius;
            }

            // What is on the back: the cape lies over it.
            if (float.IsInfinity(limit)) return;
            Vector3 local = chest.InverseTransformPoint(point);
            if (Mathf.Abs(local.x) < 0.38f && local.y > -0.75f && local.z > limit)
            {
                local.z = limit;
                point = chest.TransformPoint(local);
            }
        }

        /// <summary>How far forward the cape may come over what is on the back, in the chest's space, or infinity.</summary>
        float BackLimit()
        {
            float back = float.PositiveInfinity;
            if (underneath != null && underneath.activeInHierarchy) back = Mathf.Min(back, underneathDepth);
            return float.IsInfinity(back) ? back : back - clearance;
        }

        /// <summary>Turns each joint, from the shoulders down, so that it reaches the point below it.</summary>
        void Pose()
        {
            for (int c = 0; c < columns; c++)
            for (int r = 0; r < rows; r++)
            {
                Transform joint = joints[c * rows + r];
                Vector3 reach = r < rows - 1 ? joints[c * rows + r + 1].position : joint.TransformPoint(_tips[c]);
                Vector3 want = _points[c * (rows + 1) + r + 1];
                Vector3 from = reach - joint.position, to = want - joint.position;
                if (from.sqrMagnitude < 1e-8f || to.sqrMagnitude < 1e-8f) continue;
                joint.rotation = Quaternion.FromToRotation(from, to) * joint.rotation;
            }
        }
    }
}
