using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace Mech.Tests
{
    /// <summary>
    /// The resource raid on the ore basin: five a side, deposits whose worth is hidden until a team marks
    /// them, a share banked for every mark, mining crews that take the rest, nobody coming back, and a vote to
    /// end the battle when one side is wiped out.
    /// </summary>
    public sealed class MechRaidTests
    {
        const string BasinPath = "Assets/Scenes/MechBasin.unity";

        GameObject _player;
        MechInput _input;
        MechController _controller;
        MechMarker _marker;
        Damageable _health;
        MechRaid _raid;
        MechMatch _match;

        [TearDown]
        public void TearDown()
        {
            MechSession.Teams = null;
            // The result screen stops the clock.
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>Loads the basin. Unless asked, the bots stand still, so the test decides what happens.</summary>
        IEnumerator Load(bool botsThink = false)
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(BasinPath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            yield return SceneManager.LoadSceneAsync("MechBasin", LoadSceneMode.Single);
#endif
            _player = GameObject.Find("PlayerMech");
            Assert.IsNotNull(_player, "The basin has no PlayerMech");
            _input = _player.GetComponent<MechInput>();
            _controller = _player.GetComponent<MechController>();
            _marker = _player.GetComponent<MechMarker>();
            _health = _player.GetComponent<Damageable>();
            Assert.IsNotNull(_marker, "The pilot's mech cannot mark deposits");
            _input.readFromDevices = false;
            _input.Move = Vector2.zero;
            _input.LookDelta = Vector2.zero;
            _input.JumpHeld = _input.BoostHeld = _input.FireHeld = false;
            _raid = MechRaid.Current;
            Assert.IsNotNull(_raid, "The basin has no raid");
            _match = _raid.match;
            if (!botsThink)
                foreach (MechBotBrain brain in UnityEngine.Object.FindObjectsByType<MechBotBrain>())
                    brain.enabled = false;
            yield return Until(() => _controller.IsGrounded, 3f, "The player's mech never landed");
            yield return Until(() => !_health.IsInvulnerable, 4f, "The pilot stayed invulnerable");
        }

        static IEnumerator Until(Func<bool> condition, float timeout, string failure)
        {
            float deadline = Time.time + timeout;
            while (!condition())
            {
                if (Time.time > deadline) Assert.Fail(failure);
                yield return null;
            }
        }

        MechOreNode Core(int index) => _raid.coreNodes[index];

        /// <summary>Puts the pilot by a deposit, on the ground and still.</summary>
        IEnumerator StandBy(MechOreNode node)
        {
            Vector3 at = node.ApproachFrom(node.transform.position + Vector3.back * 20f);
            _controller.Teleport(at + Vector3.up * 0.5f, Quaternion.LookRotation(node.transform.position - at));
            _input.Move = Vector2.zero;
            yield return Until(() => _controller.IsGrounded, 3f, "The pilot never landed by the deposit");
            yield return new WaitForSeconds(0.3f);
            Assert.AreSame(node, _marker.Nearest, "The deposit is not in reach where the pilot stands");
        }

        IEnumerator StartMark(MechOreNode node)
        {
            yield return StandBy(node);
            Assert.AreEqual(MechMarker.Use.Mark, _marker.Available(out MechOreNode found));
            Assert.AreSame(node, found);
            _input.QueueUnlock();
            yield return Until(() => _marker.Marking, 1f, "The mark did not start");
        }

        [UnityTest]
        public IEnumerator Basin_FiveASideWithThreeCoreAndEightRandomDeposits()
        {
            yield return Load();
            Assert.AreEqual("MechBasin", SceneManager.GetActiveScene().name);
            Assert.IsNotNull(GameObject.Find("Basin"), "The basin has no ground");
            Assert.IsNull(GameObject.Find("City"), "The city came along into the basin");
            Assert.IsEmpty(UnityEngine.Object.FindObjectsByType<TargetDummy>(),
                "The raid map has practice targets");

            Assert.AreEqual(5, _match.BlueCount, "The blue team is not five");
            Assert.AreEqual(5, _match.RedCount, "The red team is not five");
            Assert.AreEqual(720f, _match.timeLimit, "A raid lasts 12 minutes");
            Assert.IsTrue(_match.keptElsewhere, "The match would end on the score, not on the raid");

            Assert.AreEqual(3, _raid.coreNodes.Length);
            Assert.IsTrue(_raid.coreNodes.All(node => node.core && node.Tier == MechOreTier.Core));
            Assert.IsTrue(_raid.coreNodes.All(node => node.Value >= 10000 && node.Value <= 50000));
            MechOreNode[] random = _raid.randomSpots.Where(node => node.gameObject.activeSelf).ToArray();
            Assert.AreEqual(8, random.Length, "The raid did not put out eight random deposits");
            Assert.IsTrue(random.All(node => node.Tier != MechOreTier.Core));
            Assert.IsTrue(random.All(node => node.Value >= 1000 && node.Value <= 60000));
            // Twins come up together, so neither half of the map has more.
            for (int i = 0; i < _raid.randomSpots.Length; i += 2)
                Assert.AreEqual(_raid.randomSpots[i].gameObject.activeSelf, _raid.randomSpots[i + 1].gameObject.activeSelf,
                    $"Spot {i} came up without its twin");

            // Nobody knows what anything is worth yet.
            foreach (MechOreNode node in MechOreNode.All)
            {
                Assert.IsFalse(node.KnownTo(Team.Blue));
                Assert.IsFalse(node.KnownTo(Team.Red));
            }

            // Every deposit stands on open ground a mech can reach on foot.
            foreach (MechOreNode node in MechOreNode.All)
                Assert.That(node.transform.position.y, Is.InRange(-5f, 3f), $"{node.name} is not on the floor of the basin");
        }

        [Test]
        public void Ores_TiersAreRolledByWeightWithRedTheRarestAndShareFallsByEightPoints()
        {
            var counts = new int[7];
            var random = new System.Random(5);
            for (int i = 0; i < 20000; i++) counts[(int)MechOres.RollTier(random)]++;
            Assert.AreEqual(0, counts[(int)MechOreTier.Core], "A random deposit came up as a core");
            for (var tier = MechOreTier.White; tier < MechOreTier.Red; tier++)
                Assert.Greater(counts[(int)tier], counts[(int)tier + 1], $"{tier} is not commoner than the tier above it");
            Assert.That(counts[(int)MechOreTier.Red] / 20000f, Is.InRange(0.01f, 0.03f));

            for (var tier = MechOreTier.White; tier <= MechOreTier.Core; tier++)
                for (int i = 0; i < 200; i++)
                {
                    int value = MechOres.RollValue(tier, random);
                    Vector2Int range = MechOres.Range(tier);
                    Assert.That(value, Is.InRange(range.x, range.y));
                    Assert.AreEqual(0, value % 100, "Values are whole hundreds");
                }

            var raid = new GameObject("Raid").AddComponent<MechRaid>();
            try
            {
                float[] shares = { 0.4f, 0.32f, 0.24f, 0.16f, 0.08f, 0f };
                for (int i = 0; i < shares.Length; i++) Assert.AreEqual(shares[i], raid.ShareOfMark(i), 1e-5f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(raid.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator Raid_HoldingStillByADepositMarksItAndBanksTheFirstShare()
        {
            yield return Load();
            _raid.markSeconds = 2f;
            MechOreNode node = Core(0);
            Assert.AreEqual(5, _raid.MarksLeft(Team.Blue));

            yield return StartMark(node);
            Assert.AreSame(_marker, node.Marker);
            yield return Until(() => !_marker.Marking, 3f, "The mark never finished");
            Assert.AreEqual(MechMarker.StopReason.None, _marker.LastStop);

            Assert.IsTrue(node.KnownTo(Team.Blue), "The team did not learn the deposit's value");
            Assert.IsFalse(node.KnownTo(Team.Red), "The other team learned the value too");
            MechRaid.Haul haul = _raid.HaulOf(Team.Blue);
            Assert.AreEqual(1, haul.marksUsed);
            Assert.AreEqual(Mathf.RoundToInt(node.Value * 0.4f), haul.fromMarks);
            Assert.AreEqual(4, _raid.MarksLeft(Team.Blue));
            Assert.AreEqual(0.4f, node.ShareOf(Team.Blue), 1e-5f);
            Assert.AreEqual(Mathf.RoundToInt(node.Value * 0.6f), node.Remainder);

            // A team marks a deposit once. What the key does now is call a crew.
            Assert.IsFalse(_raid.CanMark(Team.Blue, node));
            Assert.AreEqual(MechMarker.Use.CallCrew, _marker.Available(out _));

            // The second mark banks 8 points less.
            yield return StartMark(Core(1));
            yield return Until(() => !_marker.Marking, 3f, "The second mark never finished");
            Assert.AreEqual(Mathf.RoundToInt(node.Value * 0.4f) + Mathf.RoundToInt(Core(1).Value * 0.32f),
                _raid.HaulOf(Team.Blue).fromMarks);
        }

        [UnityTest]
        public IEnumerator Raid_MovingOrBeingHitBreaksAMarkAndBanksNothing()
        {
            yield return Load();
            _raid.markSeconds = 4f;
            MechOreNode node = Core(0);

            yield return StartMark(node);
            yield return new WaitForSeconds(1f);
            Assert.That(_marker.Progress01, Is.InRange(0.15f, 0.4f));
            _input.Move = Vector2.up;
            yield return Until(() => !_marker.Marking, 2f, "Walking off did not break the mark");
            _input.Move = Vector2.zero;
            Assert.AreEqual(MechMarker.StopReason.Moved, _marker.LastStop);
            Assert.IsNull(node.Marker);

            yield return StartMark(node);
            yield return new WaitForSeconds(0.5f);
            _health.ApplyDamage(new DamageInfo { amount = 5f, direction = Vector3.back });
            yield return null;
            Assert.IsFalse(_marker.Marking, "Being hit did not break the mark");
            Assert.AreEqual(MechMarker.StopReason.Hit, _marker.LastStop);

            Assert.AreEqual(0, _raid.HaulOf(Team.Blue).marksUsed, "A broken mark used up one of the team's marks");
            Assert.AreEqual(0, _raid.HaulOf(Team.Blue).fromMarks);
            Assert.IsFalse(node.KnownTo(Team.Blue), "A broken mark showed the value");
        }

        [UnityTest]
        public IEnumerator Raid_ATeamHasFiveMarks()
        {
            yield return Load();
            MechOreNode[] nodes = MechOreNode.All.Where(node => node.gameObject.activeInHierarchy).Take(6).ToArray();
            Assert.AreEqual(6, nodes.Length);
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(_raid.CanMark(Team.Blue, nodes[i]));
                _raid.CompleteMark(_marker, nodes[i]);
            }

            Assert.AreEqual(0, _raid.MarksLeft(Team.Blue));
            Assert.IsFalse(_raid.CanMark(Team.Blue, nodes[5]), "A sixth mark was allowed");
            int banked = _raid.HaulOf(Team.Blue).fromMarks;
            _raid.CompleteMark(_marker, nodes[5]);
            Assert.AreEqual(banked, _raid.HaulOf(Team.Blue).fromMarks);
            Assert.AreEqual(5, _raid.HaulOf(Team.Blue).marksUsed);
            // The other team still has all of its own.
            Assert.AreEqual(5, _raid.MarksLeft(Team.Red));
            Assert.IsTrue(_raid.CanMark(Team.Red, nodes[0]), "A deposit one team marked is closed to the other");
        }

        [UnityTest]
        public IEnumerator Raid_ACrewLandsOnlyOnAMarkedDepositAndTakesWhatTheMarksLeft()
        {
            yield return Load();
            _raid.markSeconds = 1f;
            _raid.mineSeconds = 3f;
            MechOreNode node = Core(0);

            // Not before the team has marked it.
            Assert.IsFalse(_raid.CanCallCrew(Team.Blue, node));
            Assert.IsNull(_raid.CallCrew(Team.Blue, node));

            yield return StartMark(node);
            yield return Until(() => !_marker.Marking, 2f, "The mark never finished");
            int fromMarks = _raid.HaulOf(Team.Blue).fromMarks;
            int remainder = node.Remainder;

            _input.QueueUnlock();
            yield return Until(() => node.Crew != null, 1f, "The key did not call a crew");
            MechMiningCrew crew = node.Crew;
            Assert.AreEqual(Team.Blue, crew.Team);
            Assert.IsFalse(crew.Landed);
            Assert.IsFalse(crew.Body.CanBeTargeted, "A crew on its way down can be shot");
            yield return Until(() => crew.Landed, crew.dropSeconds + 1f, "The crew never landed");
            Assert.IsTrue(crew.Body.CanBeTargeted, "A crew at work cannot be shot");
            Vector3 off = crew.transform.position - node.transform.position;
            off.y = 0f;
            Assert.That(off.magnitude, Is.InRange(2f, node.reach), "The crew did not land beside the deposit");
            Assert.Less(Mathf.Abs(crew.transform.position.y - node.transform.position.y), 2f, "The crew is not on the ground");

            yield return Until(() => node.Spent, 5f, "The crew never finished");
            Assert.AreEqual(remainder, _raid.HaulOf(Team.Blue).fromMining);
            Assert.AreEqual(fromMarks, _raid.HaulOf(Team.Blue).fromMarks);
            Assert.AreEqual(0, node.Remainder);
            Assert.IsNull(_marker.Nearest, "A spent deposit can still be worked");
        }

        [UnityTest]
        public IEnumerator Raid_ADestroyedCrewTakesNothingAndTheDepositCanBeCalledAgain()
        {
            yield return Load();
            _raid.mineSeconds = 60f;
            MechOreNode node = Core(0);
            _raid.CompleteMark(_marker, node);
            MechMiningCrew crew = _raid.CallCrew(Team.Blue, node);
            Assert.IsNotNull(crew);
            Assert.AreEqual(1, _raid.CrewsOut(Team.Blue));
            yield return Until(() => crew.Landed, crew.dropSeconds + 1f, "The crew never landed");

            Damageable body = crew.Body;
            body.ApplyDamage(new DamageInfo { amount = body.maxHealth * 2f, direction = Vector3.back });
            yield return null;
            yield return null;
            Assert.IsTrue(crew == null, "The destroyed crew is still there");
            Assert.IsNull(node.Crew);
            Assert.IsFalse(node.Spent);
            Assert.AreEqual(0, _raid.HaulOf(Team.Blue).fromMining);
            Assert.AreEqual(0, _raid.CrewsOut(Team.Blue));
            Assert.IsTrue(_raid.CanCallCrew(Team.Blue, node), "The deposit cannot be called again");

            // Two crews at most at once.
            _raid.CompleteMark(_marker, Core(1));
            _raid.CompleteMark(_marker, Core(2));
            Assert.IsNotNull(_raid.CallCrew(Team.Blue, node));
            Assert.IsNotNull(_raid.CallCrew(Team.Blue, Core(1)));
            Assert.IsFalse(_raid.CanCallCrew(Team.Blue, Core(2)), "A third crew was allowed");
        }

        [UnityTest]
        public IEnumerator Raid_WhenTimeRunsOutCrewsAtWorkFinishAndTheBiggerHaulWins()
        {
            yield return Load();
            int creditsBefore = MechMissions.Credits;
            _raid.mineSeconds = 300f;
            MechOreNode node = Core(0);
            _raid.CompleteMark(_marker, node);
            int remainder = node.Remainder;
            MechMiningCrew crew = _raid.CallCrew(Team.Blue, node);
            yield return Until(() => crew.Landed, crew.dropSeconds + 1f, "The crew never landed");

            _raid.timeLimit = _match.Elapsed + 0.5f;
            yield return Until(() => _raid.IsOver, 2f, "The raid did not end on time");
            Assert.AreEqual(MechRaid.Ending.Time, _raid.EndedBy);
            Assert.IsTrue(_match.IsOver);
            Assert.AreEqual(MechMatch.Outcome.BlueWins, _match.Result);
            Assert.AreEqual(remainder, _raid.HaulOf(Team.Blue).fromMining, "The crew at work did not finish at the end");

            MechRaid.Haul blue = _raid.HaulOf(Team.Blue);
            Assert.AreEqual(blue.Total / 5, _raid.PilotPay);
            // Winning can complete a daily mission too, which pays on top.
            Assert.GreaterOrEqual(MechMissions.Credits, creditsBefore + _raid.PilotPay, "The pilot was not paid their share");
        }

        [UnityTest]
        public IEnumerator Raid_NobodyComesBackAndAWipedTeamLetsTheOtherVoteToEnd()
        {
            yield return Load();
            Damageable[] reds = _match.redBots;
            foreach (Damageable red in reds) red.ApplyDamage(new DamageInfo { amount = red.maxHealth * 5f, direction = Vector3.back });
            yield return null;
            yield return null;
            Assert.AreEqual(0, _raid.Standing(Team.Red));
            Assert.AreEqual(Team.Blue, _raid.Survivor);
            Assert.AreEqual(Team.Red, _raid.WipedTeam);
            Assert.IsFalse(_raid.IsOver, "The battle ended before the survivors voted");

            // Long past the usual respawn, the red team is still down.
            yield return new WaitForSeconds(6f);
            Assert.IsTrue(reds.All(red => !red.IsAlive), "A red mech came back");
            Assert.IsFalse(_raid.IsOver);

            _input.QueueVote();
            yield return Until(() => _raid.IsOver, 1f, "The vote did not end the battle");
            Assert.AreEqual(MechRaid.Ending.Vote, _raid.EndedBy);
            Assert.IsTrue(_match.IsOver);
            // Nothing hauled on either side.
            Assert.AreEqual(MechMatch.Outcome.Draw, _match.Result);
        }

        [UnityTest]
        public IEnumerator Raid_WhenThePilotsTeamIsWipedTheBotsEndItAtOnceAndThePilotWatches()
        {
            yield return Load();
            var spectator = UnityEngine.Object.FindAnyObjectByType<MechSpectator>();
            Assert.IsNotNull(spectator, "The basin has no spectator view");

            _health.ApplyDamage(new DamageInfo { amount = _health.maxHealth * 5f, direction = Vector3.back });
            yield return new WaitForSeconds(MechRespawn.DownNoticeSeconds + 0.5f);
            Assert.IsFalse(_health.IsAlive, "The pilot came back");
            Assert.IsTrue(spectator.caption.gameObject.activeInHierarchy, "The pilot is not watching a teammate");
            Assert.AreNotSame(_player.transform, spectator.view.target, "The camera stayed on the pilot's wreck");

            foreach (Damageable blue in _match.blueBots)
                blue.ApplyDamage(new DamageInfo { amount = blue.maxHealth * 5f, direction = Vector3.back });
            yield return Until(() => _raid.IsOver, 2f, "The red bots did not end the battle");
            Assert.AreEqual(MechRaid.Ending.Vote, _raid.EndedBy);
            Assert.AreEqual(Team.Blue, _raid.WipedTeam);
        }

        [UnityTest]
        public IEnumerator Raid_BotsGoAndMarkDeposits()
        {
            yield return Load(botsThink: true);
            _raid.markSeconds = 2f;
            // Nobody can be aimed at, so the bots' only business is the deposits. Left to fight, they can
            // keep breaking each other's marks for longer than the test waits.
            foreach (Damageable unit in Damageable.Active) unit.targetable = false;
            yield return Until(() => _raid.HaulOf(Team.Blue).marksUsed > 0 && _raid.HaulOf(Team.Red).marksUsed > 0, 60f,
                "The bots of both teams did not mark a deposit within a minute");
        }

        /// <summary>Stands in for the host's game: hears what this game asks, and decides nothing itself.</summary>
        sealed class FollowingLink : IMechRaidLink
        {
            public readonly System.Collections.Generic.List<string> asked = new System.Collections.Generic.List<string>();
            public bool Decides => false;
            public void AskMark(Team team, MechOreNode node) => asked.Add($"mark {team} {node.name}");
            public void AskCrew(Team team, MechOreNode node) => asked.Add($"crew {team} {node.name}");
            public void AskVote(Team team) => asked.Add($"vote {team}");
            public int PilotsOn(Team team) => 1;
        }

        [UnityTest]
        public IEnumerator Online_AGameThatFollowsAsksAndShowsOnlyWhatTheHostDecides()
        {
            yield return Load();
            var link = new FollowingLink();
            _raid.link = link;
            _raid.mineSeconds = 1f;
            MechOreNode node = Core(0);

            // A finished mark is asked for, and banks nothing until the host says it did.
            _raid.CompleteMark(_marker, node);
            CollectionAssert.AreEqual(new[] { $"mark Blue {node.name}" }, link.asked);
            Assert.AreEqual(0, _raid.HaulOf(Team.Blue).marksUsed);
            _raid.MarkedElsewhere(Team.Blue, node, 0.4f, 1234);
            Assert.AreEqual(1, _raid.HaulOf(Team.Blue).marksUsed);
            Assert.AreEqual(1234, _raid.HaulOf(Team.Blue).fromMarks);
            Assert.IsTrue(node.KnownTo(Team.Blue));

            // So is a crew, which lands where the host put it and finishes when the host says.
            Assert.IsNull(_raid.CallCrew(Team.Blue, node));
            Assert.AreEqual($"crew Blue {node.name}", link.asked[1]);
            Assert.IsNull(node.Crew);
            Vector3 spot = node.transform.position + new Vector3(4f, 0f, 0f);
            _raid.CrewCalledElsewhere(Team.Blue, node, spot);
            MechMiningCrew crew = node.Crew;
            Assert.IsNotNull(crew);
            yield return Until(() => crew.Landed, crew.dropSeconds + 1f, "The crew never landed");
            Assert.Less(Vector3.Distance(crew.transform.position, spot), 0.01f, "The crew did not land on the host's spot");
            yield return new WaitForSeconds(1.5f);
            Assert.IsFalse(node.Spent, "The crew finished without the host");
            _raid.CrewDoneElsewhere(node, Team.Blue, 777);
            Assert.IsTrue(node.Spent);
            Assert.AreEqual(777, _raid.HaulOf(Team.Blue).fromMining);

            // The clock running out ends nothing here; the host's end does.
            _raid.timeLimit = 0.5f;
            yield return new WaitForSeconds(1f);
            Assert.IsFalse(_raid.IsOver, "The raid ended without the host");
            _raid.FinishedElsewhere(MechRaid.Ending.Time, Team.Blue, new[] { 1234, 50 }, new[] { 777, 0 }, new[] { 1, 1 });
            Assert.IsTrue(_raid.IsOver);
            Assert.IsTrue(_match.IsOver);
            Assert.AreEqual(MechMatch.Outcome.BlueWins, _match.Result);
            Assert.AreEqual(2011, _raid.HaulOf(Team.Blue).Total);
            Assert.AreEqual(Mathf.RoundToInt(2011 / 5f), _raid.PilotPay);
        }

        [Test]
        public void Room_ARaidFillsFiveSeatsASideWithBots()
        {
            var room = MechRoom.From(new MechTeams { map = "map.basin" }, "P", new MechLoadoutChoice());
            Assert.IsTrue(room.Raid);
            Assert.AreEqual(5, room.Strength(0), "The pilot and four bots");
            Assert.AreEqual(5, room.Strength(1));
            Assert.IsFalse(room.ToggleBot(1), "A raid's bots cannot be taken out");

            // A battle map keeps all five seats a side, and lets the pilot take its bots out.
            Assert.IsTrue(room.SetMap("map.city"));
            Assert.IsTrue(room.IsOpen(4) && room.IsOpen(9));
            Assert.AreEqual(MechSeatKind.Empty, room.Kind(4), "Off a raid only the bots asked for fight");
            Assert.IsTrue(room.ToggleBot(4));
            Assert.AreEqual(MechSeatKind.Bot, room.Kind(4));
        }
    }
}
