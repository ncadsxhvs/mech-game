using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Mech
{
    /// <summary>
    /// What the pilot sees of a resource raid. Under the score: who still stands, the team's marks, its haul
    /// and its crews. Under the aim: the key to press by a deposit and the bar of a mark. Over the deposits in
    /// view: their colour, and their value once the team knows it, or how long a crew of the team still has to
    /// work. In the middle: what a mark revealed. At the top: what the team did, and when the other team is
    /// wiped out, the key that ends the match.
    /// </summary>
    public sealed class MechRaidHud : MonoBehaviour
    {
        public Damageable player;
        public MechMarker marker;
        public Camera worldCamera;
        public RectTransform canvasRect;

        [Header("Status")]
        public TMP_Text status;

        [Header("Under the aim")]
        public GameObject panel;
        public TMP_Text prompt;
        public GameObject bar;
        [Tooltip("Its right anchor is how far the mark has come.")]
        public RectTransform barFill;

        [Header("News")]
        [Tooltip("What a mark of the team revealed, in large letters.")]
        public TMP_Text reveal;
        [Tooltip("Optional. The backing behind the reveal, shown with it.")]
        public GameObject revealBacking;
        [Tooltip("One line of what the team did.")]
        public TMP_Text news;
        [Tooltip("The line that offers to end the match.")]
        public TMP_Text vote;

        [Header("Over the deposits")]
        [Tooltip("Copied once per deposit in view.")]
        public TMP_Text labelTemplate;
        [Tooltip("Deposits further than this many metres get no label.")]
        public float labelRange = 90f;

        [Tooltip("Seconds a reveal and a line of news stay on screen.")]
        public float noticeSeconds = 5f;
        public Color promptColor = Color.white;
        public Color markColor = new Color(1f, 0.82f, 0.35f);
        public Color stoppedColor = new Color(1f, 0.45f, 0.4f);
        public Color allyColor = new Color(0.45f, 0.75f, 1f);

        float _revealUntil, _newsUntil, _stoppedAt = float.NegativeInfinity;
        MechMarker.StopReason _stopReason;
        readonly List<TMP_Text> _labels = new List<TMP_Text>();
        Canvas _canvas;
        string _statusShown;

        static MechRaid Raid => MechRaid.Current;

        void OnEnable()
        {
            MechMarker.Stopped += OnStopped;
            MechRaid.Marked += OnMarked;
            MechRaid.CrewCalled += OnCrewCalled;
            MechRaid.CrewDone += OnCrewDone;
            MechRaid.CrewLost += OnCrewLost;
        }

        void OnDisable()
        {
            MechMarker.Stopped -= OnStopped;
            MechRaid.Marked -= OnMarked;
            MechRaid.CrewCalled -= OnCrewCalled;
            MechRaid.CrewDone -= OnCrewDone;
            MechRaid.CrewLost -= OnCrewLost;
        }

        Team Own => player != null ? player.team : Team.Blue;

        void OnStopped(MechMarker who)
        {
            if (who != marker) return;
            _stopReason = who.LastStop;
            _stoppedAt = Time.time;
        }

        void OnMarked(Team team, MechOreNode node, int banked)
        {
            if (team != Own || Raid == null) return;
            // The tier in its colour, the rest in white so it reads over the crystals.
            string tier = $"<color=#{ColorUtility.ToHtmlStringRGB(MechOres.Colour(node.Tier))}>{Label(node)}</color>";
            ShowReveal(MechText.F("{0} DEPOSIT  -  {1}", tier, MechOres.Amount(node.Value)) + "\n<size=70%>" +
                       MechText.F("Your team banks {0}%: {1}", Mathf.RoundToInt(node.ShareOf(team) * 100f),
                           MechOres.Amount(banked)) + "</size>",
                Color.white);
        }

        void OnCrewCalled(MechMiningCrew crew)
        {
            if (crew.Team != Own) return;
            ShowNews(MechText.F("A mining crew is on its way to the {0} deposit.", Label(crew.Node)), allyColor);
        }

        void OnCrewDone(MechMiningCrew crew, int taken)
        {
            if (crew.Team != Own || (Raid != null && Raid.IsOver)) return;
            ShowNews(MechText.F("Your crew finished: +{0}", MechOres.Amount(taken)), markColor);
        }

        void OnCrewLost(MechMiningCrew crew)
        {
            ShowNews(crew.Team == Own
                    ? MechText.T("Your mining crew was destroyed.")
                    : MechText.T("An enemy mining crew was destroyed."),
                crew.Team == Own ? stoppedColor : allyColor);
        }

        static string Label(MechOreNode node) => node == null ? string.Empty : MechOres.Name(node.Tier);

        void ShowReveal(string text, Color colour)
        {
            if (reveal == null) return;
            reveal.text = text;
            reveal.color = colour;
            _revealUntil = Time.time + noticeSeconds;
        }

        void ShowNews(string text, Color colour)
        {
            if (news == null) return;
            news.text = text;
            news.color = colour;
            _newsUntil = Time.time + noticeSeconds;
        }

        void LateUpdate()
        {
            MechRaid raid = Raid;
            bool on = raid != null && player != null && !raid.IsOver;
            if (status != null && status.gameObject.activeSelf != on) status.gameObject.SetActive(on);
            if (!on)
            {
                SetPrompt(null, promptColor, -1f);
                if (vote != null) vote.gameObject.SetActive(false);
                if (reveal != null) reveal.gameObject.SetActive(false);
                if (revealBacking != null) revealBacking.SetActive(false);
                if (news != null) news.gameObject.SetActive(false);
                HideLabels(0);
                return;
            }

            ShowStatus(raid);
            ShowOwnWork(raid);
            ShowVote(raid);
            // Down, the screens about being destroyed have the middle of the screen.
            bool revealed = Time.time < _revealUntil && player.IsAlive;
            if (reveal != null && reveal.gameObject.activeSelf != revealed) reveal.gameObject.SetActive(revealed);
            if (revealBacking != null && revealBacking.activeSelf != revealed) revealBacking.SetActive(revealed);
            if (news != null) news.gameObject.SetActive(Time.time < _newsUntil);
            ShowLabels(raid);
        }

        void ShowStatus(MechRaid raid)
        {
            Team own = Own, other = own == Team.Blue ? Team.Red : Team.Blue;
            MechRaid.Haul haul = raid.HaulOf(own);
            string text = MechText.F("ALIVE {0} - {1}", raid.Standing(own), raid.Standing(other)) + "     " +
                          MechText.F("MARKS {0} / {1}", raid.MarksLeft(own), raid.marksPerTeam) + "     " +
                          MechText.F("HAUL {0}", MechOres.Amount(haul.Total)) + "     " +
                          MechText.F("CREWS {0} / {1}", raid.CrewsOut(own), raid.crewsPerTeam);
            if (text == _statusShown) return;
            _statusShown = text;
            status.text = text;
        }

        void ShowOwnWork(MechRaid raid)
        {
            if (marker == null)
            {
                SetPrompt(null, promptColor, -1f);
                return;
            }

            string key = MechKeys.Label(MechKey.Unlock);
            if (marker.Marking)
            {
                SetPrompt(MechText.F("MARKING  {0} s  -  HOLD STILL", Mathf.CeilToInt(marker.SecondsLeft)), markColor,
                    marker.Progress01);
                return;
            }

            if (Time.time - _stoppedAt < 2f && _stopReason != MechMarker.StopReason.None &&
                _stopReason != MechMarker.StopReason.MatchOver)
            {
                string why = _stopReason switch
                {
                    MechMarker.StopReason.Moved => "Mark broken: you moved.",
                    MechMarker.StopReason.Hit => "Mark broken: you were hit.",
                    MechMarker.StopReason.KnockedDown => "Mark broken: you were knocked down.",
                    _ => "Mark broken.",
                };
                SetPrompt(MechText.T(why), stoppedColor, -1f);
                return;
            }

            if (!marker.Ready)
            {
                SetPrompt(null, promptColor, -1f);
                return;
            }

            MechOreNode node = marker.Nearest;
            if (node == null)
            {
                SetPrompt(null, promptColor, -1f);
                return;
            }

            Team own = Own;
            switch (marker.Available(out _))
            {
                case MechMarker.Use.Mark:
                    SetPrompt(MechText.F("{0}  MARK THE {1} DEPOSIT  -  {2} s, HOLD STILL, BANKS {3}%", key, Label(node),
                        Mathf.RoundToInt(raid.markSeconds), Mathf.RoundToInt(raid.NextShare(own) * 100f)), promptColor, -1f);
                    return;
                case MechMarker.Use.CallCrew:
                    SetPrompt(MechText.F("{0}  CALL A MINING CREW  -  TAKES {1} IN {2}", key,
                        MechOres.Amount(node.Remainder), Clock(raid.mineSeconds)), promptColor, -1f);
                    return;
            }

            // Nothing the key can do here: say why.
            string reason = node.Crew != null ? node.Crew.Team == own
                    ? MechText.T("Your crew is mining this deposit.")
                    : MechText.T("An enemy crew is mining this deposit!")
                : node.Marker != null ? MechText.T("Somebody is marking this deposit.")
                : node.MarkedBy(own) ? MechText.T("Your team has its most crews out already.")
                : raid.MarksLeft(own) <= 0 ? MechText.T("Your team has no marks left.")
                : null;
            SetPrompt(reason, node.Crew != null && node.Crew.Team != own ? stoppedColor : promptColor, -1f);
        }

        void ShowVote(MechRaid raid)
        {
            if (vote == null) return;
            bool offered = raid.Survivor == Own;
            if (vote.gameObject.activeSelf != offered) vote.gameObject.SetActive(offered);
            if (!offered) return;
            string votes = raid.VotesNeeded > 1
                ? "  " + MechText.F("({0} OF {1} VOTES)", raid.VotesIn, raid.VotesNeeded)
                : string.Empty;
            vote.text = MechText.F("THE ENEMY TEAM IS WIPED OUT  -  {0}  END THE BATTLE NOW", MechKeys.Label(MechKey.Vote)) +
                        votes + "\n" + MechText.T("Crews at work finish their work when it ends.");
        }

        static string Clock(float seconds)
        {
            int whole = Mathf.CeilToInt(seconds);
            return $"{whole / 60}:{whole % 60:00}";
        }

        void SetPrompt(string text, Color colour, float progress)
        {
            if (panel == null) return;
            bool show = !string.IsNullOrEmpty(text);
            if (panel.activeSelf != show) panel.SetActive(show);
            if (!show) return;
            prompt.text = text;
            prompt.color = colour;
            bool hasBar = progress >= 0f;
            if (bar != null && bar.activeSelf != hasBar) bar.SetActive(hasBar);
            if (hasBar && barFill != null) barFill.anchorMax = new Vector2(progress, 1f);
        }

        // ---- Labels over the deposits ----

        void ShowLabels(MechRaid raid)
        {
            if (labelTemplate == null || worldCamera == null || canvasRect == null)
            {
                HideLabels(0);
                return;
            }

            if (_canvas == null) _canvas = canvasRect.GetComponent<Canvas>();
            Camera canvasCamera = _canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _canvas.worldCamera
                : null;
            Team own = Own;
            Vector3 eye = worldCamera.transform.position;
            // Nearest first: a nearer deposit keeps its place and a further one whose label would cover it
            // moves up out of its way.
            _nearby.Clear();
            // The deposit the pilot stands at has the prompt instead.
            MechOreNode here = marker != null && player.IsAlive ? marker.Nearest : null;
            foreach (MechOreNode node in MechOreNode.All)
            {
                if (node == here) continue;
                Vector3 top = node.transform.position + Vector3.up * (node.core ? 6.5f : 4f);
                float sqr = (top - eye).sqrMagnitude;
                if (sqr <= labelRange * labelRange) _nearby.Add((sqr, node));
            }

            _nearby.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            _placed.Clear();
            int used = 0;
            foreach ((float _, MechOreNode node) in _nearby)
            {
                Vector3 top = node.transform.position + Vector3.up * (node.core ? 6.5f : 4f);
                Vector3 screen = worldCamera.WorldToScreenPoint(top);
                if (screen.z <= 0f) continue;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, canvasCamera,
                        out Vector2 local)) continue;

                TMP_Text label = Label(used++);
                label.text = LabelText(node, own);
                label.color = node.Spent ? new Color(1f, 1f, 1f, 0.45f) : MechOres.Colour(node.Tier);
                float width = Mathf.Min(label.preferredWidth, label.rectTransform.sizeDelta.x) + 12f;
                float height = label.rectTransform.sizeDelta.y;
                var rect = new Rect(local.x - width * 0.5f, local.y - height * 0.5f, width, height);
                for (int tries = 0; tries < 6 && Overlaps(rect); tries++) rect.y += height;
                _placed.Add(rect);
                label.rectTransform.anchoredPosition = rect.center;
            }

            HideLabels(used);
        }

        readonly List<(float, MechOreNode)> _nearby = new List<(float, MechOreNode)>();
        readonly List<Rect> _placed = new List<Rect>();

        bool Overlaps(Rect rect)
        {
            foreach (Rect other in _placed)
                if (other.Overlaps(rect)) return true;
            return false;
        }

        string LabelText(MechOreNode node, Team own)
        {
            string name = Label(node);
            if (node.Spent) return MechText.F("{0}  -  SPENT", name);
            if (node.Crew != null && node.Crew.Team == own)
                return node.Crew.Landed
                    ? MechText.F("{0}  -  MINING {1}", name, Clock(node.Crew.SecondsLeft))
                    : MechText.F("{0}  -  CREW LANDING", name);
            return node.KnownTo(own)
                ? MechText.F("{0}  -  {1}  -  MARKED", name, MechOres.Amount(node.Value))
                : MechText.F("{0}  -  ?", name);
        }

        TMP_Text Label(int index)
        {
            while (_labels.Count <= index)
            {
                TMP_Text copy = Instantiate(labelTemplate, labelTemplate.transform.parent);
                copy.name = "DepositLabel";
                _labels.Add(copy);
            }

            TMP_Text label = _labels[index];
            if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
            return label;
        }

        void HideLabels(int from)
        {
            for (int i = from; i < _labels.Count; i++)
                if (_labels[i].gameObject.activeSelf) _labels[i].gameObject.SetActive(false);
        }
    }
}
