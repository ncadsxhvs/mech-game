using System.Collections.Generic;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// The ways through a map built of lanes: points where lanes meet or turn, and the straight runs between
    /// them. A bot that cannot see its enemy follows the shortest run of lanes to it instead of walking into
    /// the wall between them. Maps that are open enough to cross in a straight line have none.
    /// </summary>
    public sealed class MechRoutes : MonoBehaviour
    {
        /// <summary>The routes of the map being played, if it has any.</summary>
        public static MechRoutes Current { get; private set; }

        [Tooltip("Where lanes meet or turn, on the ground.")]
        public Vector3[] points = new Vector3[0];
        [Tooltip("Pairs of points joined by a straight, clear lane.")]
        public Vector2Int[] links = new Vector2Int[0];

        [Tooltip("Height above the ground at which a lane is checked for a clear way, about a mech's waist.")]
        public float checkHeight = 1.2f;
        [Tooltip("Half the width a mech needs to get through.")]
        public float checkRadius = 0.6f;

        List<int>[] _neighbours;
        float[] _cost;
        int[] _previous;
        bool[] _done;
        readonly List<int> _path = new List<int>();
        static readonly RaycastHit[] s_Hits = new RaycastHit[16];

        void OnEnable()
        {
            Current = this;
            Prepare();
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
        }

        void Prepare()
        {
            _neighbours = new List<int>[points.Length];
            for (int i = 0; i < points.Length; i++) _neighbours[i] = new List<int>();
            foreach (Vector2Int link in links)
            {
                _neighbours[link.x].Add(link.y);
                _neighbours[link.y].Add(link.x);
            }

            _cost = new float[points.Length];
            _previous = new int[points.Length];
            _done = new bool[points.Length];
        }

        /// <summary>
        /// Where a mech at <paramref name="from"/> should head next to get to <paramref name="to"/>: the
        /// furthest point along the shortest run of lanes that it can walk to in a straight line. Null when
        /// it can walk straight there already, or when it is nowhere near a lane.
        /// </summary>
        public Vector3? NextStep(Vector3 from, Vector3 to)
        {
            if (points.Length == 0 || Clear(from, to)) return null;
            if (_neighbours == null || _neighbours.Length != points.Length) Prepare();

            int start = NearestClear(from);
            int goal = NearestClear(to);
            if (start < 0 || goal < 0) return null;
            if (!ShortestPath(start, goal)) return null;

            // Cut every corner the mech can see past: skip ahead to the last point of the path in plain view.
            Vector3 step = points[_path[0]];
            for (int i = 1; i < _path.Count; i++)
            {
                if (!Clear(from, points[_path[i]])) break;
                step = points[_path[i]];
            }

            return step;
        }

        /// <summary>The point nearest to a place that a mech there could walk to in a straight line, or -1.</summary>
        int NearestClear(Vector3 place)
        {
            int best = -1;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 offset = points[i] - place;
                offset.y = 0f;
                float sqr = offset.sqrMagnitude;
                if (sqr >= bestSqr || !Clear(place, points[i])) continue;
                best = i;
                bestSqr = sqr;
            }

            return best;
        }

        /// <summary>Dijkstra over the points, leaving the path from start to goal in <see cref="_path"/>.</summary>
        bool ShortestPath(int start, int goal)
        {
            for (int i = 0; i < points.Length; i++)
            {
                _cost[i] = float.MaxValue;
                _previous[i] = -1;
                _done[i] = false;
            }

            _cost[start] = 0f;
            while (true)
            {
                int current = -1;
                for (int i = 0; i < points.Length; i++)
                    if (!_done[i] && _cost[i] < float.MaxValue && (current < 0 || _cost[i] < _cost[current]))
                        current = i;
                if (current < 0) return false;
                if (current == goal) break;
                _done[current] = true;
                foreach (int next in _neighbours[current])
                {
                    float cost = _cost[current] + Vector3.Distance(points[current], points[next]);
                    if (cost >= _cost[next]) continue;
                    _cost[next] = cost;
                    _previous[next] = current;
                }
            }

            _path.Clear();
            for (int at = goal; at >= 0; at = _previous[at]) _path.Add(at);
            _path.Reverse();
            return true;
        }

        /// <summary>
        /// Whether a mech could walk from one place to the other in a straight line: nothing of the level in
        /// the way at waist height. Mechs and practice targets do not count, they move or get fought.
        /// </summary>
        public bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 a = new Vector3(from.x, from.y + checkHeight, from.z);
            Vector3 b = new Vector3(to.x, to.y + checkHeight, to.z);
            Vector3 along = b - a;
            float distance = along.magnitude;
            if (distance < 0.01f) return true;
            int count = Physics.SphereCastNonAlloc(a, checkRadius, along / distance, s_Hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                // A cast that starts inside a collider reports it at distance zero. The ground under a mech
                // standing on a slope is not in the way.
                if (s_Hits[i].distance <= 0f) continue;
                if (s_Hits[i].collider.GetComponentInParent<Damageable>() != null) continue;
                return false;
            }

            return true;
        }
    }
}
