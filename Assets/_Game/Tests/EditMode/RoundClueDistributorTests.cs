using System;
using System.Collections.Generic;
using System.Linq;
using GW_Devpirot.Data;
using GW_Devpirot.Items.Lab;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using GW_Devpirot.UI;
using Fusion;
using NUnit.Framework;
using UnityEngine;
using Assert = NUnit.Framework.Assert;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 라운드 핵심 단서의 결정적 분배 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class RoundClueDistributorTests
    {
        [Test]
        public void Distribute_FourPlayers_AssignsFourDistinctCluesInOrder()
        {
            var result = RoundClueDistributor.Distribute(
                new[] { 8, 1, 5, 3 },
                LabKeyIdentity.CardRed,
                LabKeyIdentity.FloppyBlue,
                17 * 60 + 30);

            Assert.That(result[1].Single().Kind, Is.EqualTo(RoundClueKind.CorrectKeyKind));
            Assert.That(result[1].Single().IntegerValue, Is.EqualTo((int)LabKeyKind.Card));

            Assert.That(result[3].Single().Kind, Is.EqualTo(RoundClueKind.CorrectKeyColor));
            Assert.That(result[3].Single().IntegerValue, Is.EqualTo((int)VaultKeyColor.Red));

            Assert.That(result[5].Single().Kind, Is.EqualTo(RoundClueKind.TrapKey));
            Assert.That(result[5].Single().IntegerValue, Is.EqualTo((int)LabKeyIdentity.FloppyBlue));

            Assert.That(result[8].Single().Kind, Is.EqualTo(RoundClueKind.ArrestTime));
            Assert.That(result[8].Single().IntegerValue, Is.EqualTo(1050));
            Assert.That(RoundClueFormatter.Format(result[8].Single()), Is.EqualTo("경찰은 17:30에 도착함"));
        }
        [Test]
        public void Distribute_ThreePlayers_GivesOneUniqueCoreClueEach()
        {
            var result = RoundClueDistributor.Distribute(new[] { 9, 2, 5 }, CreateCoreClues());

            CollectionAssert.AreEquivalent(new[] { 2, 5, 9 }, result.Keys);
            Assert.That(result.Values.All(clues => clues.Count == 1), Is.True);
            Assert.That(result.Values.SelectMany(clues => clues).Select(clue => clue.Kind).Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void Distribute_TwoPlayers_AssignsTwoAndOneWithoutDroppingClues()
        {
            var result = RoundClueDistributor.Distribute(new[] { 8, 3 }, CreateCoreClues());

            CollectionAssert.AreEqual(new[] { 2, 1 }, result.OrderBy(pair => pair.Key).Select(pair => pair.Value.Count));
            Assert.That(result.Values.Sum(clues => clues.Count), Is.EqualTo(3));
        }

        [Test]
        public void Distribute_FourPlayers_RepeatsFirstClueForFourthSortedPlayer()
        {
            var result = RoundClueDistributor.Distribute(new[] { 8, 1, 5, 3 }, CreateCoreClues());

            Assert.That(result[8].Single().Kind, Is.EqualTo(RoundClueKind.ArrestTime));
        }

        [Test]
        public void Distribute_DuplicatePlayerIds_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => RoundClueDistributor.Distribute(new[] { 1, 1 }, CreateCoreClues()));
        }

        [Test]
        public void Distribute_EmptyPlayers_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => RoundClueDistributor.Distribute(Array.Empty<int>(), CreateCoreClues()));
        }

        [TestCase(2)]
        [TestCase(5)]
        public void Distribute_InvalidClueCount_ThrowsArgumentException(int clueCount)
        {
            RoundClueDTO[] clues = Enumerable.Range(0, clueCount)
                .Select(index => new RoundClueDTO { Kind = (RoundClueKind)((index % 3) + 1), IntegerValue = index })
                .ToArray();

            Assert.Throws<ArgumentException>(() => RoundClueDistributor.Distribute(new[] { 1, 2 }, clues));
        }

        /// <summary>
        /// [기능]: 한 번 섞은 진실 단서를 인원별 수량 그대로 재추첨 없이 배정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void ShuffledClues_DistributePreservesTruthAndCountsWithoutReroll(int playerCount)
        {
            int[][] counts = { new[] { 4 }, new[] { 2, 2 }, new[] { 1, 1, 2 }, new[] { 1, 1, 1, 1 } };
            int calls = 0;
            var shuffled = RoundClueDistributor.CreateShuffledCoreClues(
                LabKeyIdentity.CardRed, LabKeyIdentity.FloppyBlue, 1050,
                (min, max) => { calls++; return min; });
            var original = RoundClueDistributor.CreateCoreClues(
                LabKeyIdentity.CardRed, LabKeyIdentity.FloppyBlue, 1050);
            var players = Enumerable.Range(1, playerCount).Reverse().ToArray();
            var result = RoundClueDistributor.Distribute(players, shuffled);
            var repeated = RoundClueDistributor.Distribute(players, shuffled);

            Assert.That(calls, Is.EqualTo(3));
            Assert.That(shuffled.Select(clue => clue.Kind), Is.Not.EqualTo(original.Select(clue => clue.Kind)));
            CollectionAssert.AreEquivalent(original, result.Values.SelectMany(clues => clues));
            CollectionAssert.AreEqual(counts[playerCount - 1], result.OrderBy(pair => pair.Key).Select(pair => pair.Value.Count));
            foreach (int player in players)
                CollectionAssert.AreEqual(result[player], repeated[player]);
        }

        /// <summary>
        /// [기능]: 동일 시드는 같은 단서 순서를 만들며 잘못된 RNG는 거부합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ShuffledClues_SeedIsRepeatableAndInvalidRngIsRejected()
        {
            var first = new System.Random(19);
            var second = new System.Random(19);
            CollectionAssert.AreEqual(
                RoundClueDistributor.CreateShuffledCoreClues(LabKeyIdentity.CardRed, LabKeyIdentity.FloppyBlue, 1050, first.Next),
                RoundClueDistributor.CreateShuffledCoreClues(LabKeyIdentity.CardRed, LabKeyIdentity.FloppyBlue, 1050, second.Next));
            Assert.Throws<ArgumentNullException>(() => RoundClueDistributor.CreateShuffledCoreClues(
                LabKeyIdentity.CardRed, LabKeyIdentity.FloppyBlue, 1050, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => RoundClueDistributor.CreateShuffledCoreClues(
                LabKeyIdentity.CardRed, LabKeyIdentity.FloppyBlue, 1050, (min, max) => max));
        }

        private static RoundClueDTO[] CreateCoreClues()
        {
            return new[]
            {
                new RoundClueDTO { Kind = RoundClueKind.ArrestTime, IntegerValue = 30 },
                new RoundClueDTO { Kind = RoundClueKind.CorrectKey, IntegerValue = 2 },
                new RoundClueDTO { Kind = RoundClueKind.TrapKey, IntegerValue = 4 }
            };
        }
    }

    public sealed class PlayerRoundClueHandlerTests
    {
        [Test]
        public void ApplyClues_DuplicateKind_LeavesExistingStateUnchanged()
        {
            GameObject gameObject = new GameObject(nameof(PlayerRoundClueHandlerTests));
            try
            {
                PlayerRoundClueHandler handler = gameObject.AddComponent<PlayerRoundClueHandler>();
                handler.ApplyClues(new[] { CreateClue(RoundClueKind.ArrestTime, 30) });

                Assert.Throws<ArgumentException>(() => handler.ApplyClues(new[]
                {
                    CreateClue(RoundClueKind.TrapKey, 1),
                    CreateClue(RoundClueKind.TrapKey, 2)
                }));
                Assert.That(handler.Clues.Count, Is.EqualTo(1));
                Assert.That(handler.Clues[0].Kind, Is.EqualTo(RoundClueKind.ArrestTime));
                Assert.That(handler.Clues[0].IntegerValue, Is.EqualTo(30));
                Assert.That(handler.ReceivedCluesRevision, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void ApplyClues_SamePayloadTwice_IncrementsActualReceiveRevisionTwice()
        {
            GameObject gameObject = new GameObject(nameof(PlayerRoundClueHandlerTests));
            try
            {
                PlayerRoundClueHandler handler = gameObject.AddComponent<PlayerRoundClueHandler>();
                RoundClueDTO[] clues = { CreateClue(RoundClueKind.CorrectKey, 2) };

                handler.ApplyClues(clues);
                handler.ApplyClues(clues);

                Assert.That(handler.ReceivedCluesRevision, Is.EqualTo(2));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void ClearClues_RemovesCluesAndRaisesChangedEvent()
        {
            GameObject gameObject = new GameObject(nameof(PlayerRoundClueHandlerTests));
            try
            {
                PlayerRoundClueHandler handler = gameObject.AddComponent<PlayerRoundClueHandler>();
                handler.ApplyClues(new[] { CreateClue(RoundClueKind.CorrectKey, 2) });
                int eventCount = 0;
                IReadOnlyList<RoundClueDTO> eventClues = null;
                handler.CluesChanged += clues =>
                {
                    eventCount++;
                    eventClues = clues;
                };

                handler.ClearClues();

                Assert.That(handler.Clues, Is.Empty);
                Assert.That(handler.ReceivedCluesRevision, Is.Zero);
                Assert.That(eventCount, Is.EqualTo(1));
                Assert.That(eventClues, Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }
        }

        [Test]
        public void ReceiveRoundClues_HasStateToInputAuthorityRpcContract()
        {
            RpcAttribute attribute = (RpcAttribute)Attribute.GetCustomAttribute(
                typeof(PlayerRoundClueHandler).GetMethod(nameof(PlayerRoundClueHandler.RPC_ReceiveRoundClues)),
                typeof(RpcAttribute));

            Assert.That(attribute, Is.Not.Null);
            Assert.That(attribute.Sources, Is.EqualTo((int)RpcSources.StateAuthority));
            Assert.That(attribute.Targets, Is.EqualTo((int)RpcTargets.InputAuthority));
        }

        private static RoundClueDTO CreateClue(RoundClueKind kind, int value)
        {
            return new RoundClueDTO { Kind = kind, IntegerValue = value };
        }
    }

}
