using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// The kill feed: one line for every mech destroyed in the fight, newest on top, saying who destroyed
    /// whom, each name in the colour of its team. Practice targets are not news.
    /// </summary>
    public sealed class MechKillFeed : MonoBehaviour
    {
        public MechMatch match;
        [Tooltip("The lines, top one first. Each sits on its own backing, which is what gets hidden.")]
        public TMP_Text[] lines = System.Array.Empty<TMP_Text>();
        public float lineSeconds = 6f;
        public Color blueColor = new Color(0.45f, 0.75f, 1f);
        public Color redColor = new Color(1f, 0.4f, 0.35f);

        /// <summary>How many lines are up.</summary>
        public int Count => _entries.Count;
        /// <summary>What the newest line says, tags and all. Empty when the feed is empty.</summary>
        public string Newest => _entries.Count > 0 ? Text(_entries[0]) : string.Empty;

        /// <summary>Who destroyed whom. Kept as the mechs themselves, so a line can be written again in another language.</summary>
        struct Entry
        {
            public Damageable attacker;
            public Damageable victim;
            public float at;
        }

        readonly List<Entry> _entries = new List<Entry>();
        bool _stale = true;

        void OnEnable()
        {
            Damageable.AnyDestroyed += OnDestroyed;
            MechSettings.Changed += Forget;
        }

        void OnDisable()
        {
            Damageable.AnyDestroyed -= OnDestroyed;
            MechSettings.Changed -= Forget;
        }

        /// <summary>The language may have changed, so the lines are written again.</summary>
        void Forget() => _stale = true;

        void OnDestroyed(Damageable victim, DamageInfo info)
        {
            if (match == null || victim.practice || match.Callsign(victim) == null) return;
            Damageable attacker = info.source != null ? info.source.GetComponent<Damageable>() : null;
            _entries.Insert(0, new Entry { attacker = attacker, victim = victim, at = Time.time });
            if (_entries.Count > lines.Length) _entries.RemoveRange(lines.Length, _entries.Count - lines.Length);
            _stale = true;
        }

        string Text(Entry entry)
        {
            string lost = Name(entry.victim);
            string won = Name(entry.attacker);
            return won != null ? MechText.F("{0}  destroyed  {1}", won, lost) : MechText.F("{0}  was destroyed", lost);
        }

        /// <summary>A mech's callsign in the colour of its team, or null for something without one.</summary>
        string Name(Damageable mech)
        {
            string callsign = match.Callsign(mech);
            if (callsign == null) return null;
            Color color = mech.team == Team.Blue ? blueColor : redColor;
            return $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{callsign}</color>";
        }

        void LateUpdate()
        {
            for (int i = _entries.Count - 1; i >= 0; i--)
            {
                if (Time.time - _entries[i].at < lineSeconds) continue;
                _entries.RemoveAt(i);
                _stale = true;
            }

            if (!_stale) return;
            _stale = false;
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i] == null) continue;
                bool shown = i < _entries.Count;
                GameObject row = lines[i].transform.parent.gameObject;
                if (row.activeSelf != shown) row.SetActive(shown);
                if (shown) lines[i].text = Text(_entries[i]);
            }
        }
    }
}
