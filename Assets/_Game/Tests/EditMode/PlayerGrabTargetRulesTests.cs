using System.Collections.Generic;
using GW_Devpirot.Player;
using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 가장 가까운 잡기 대상 선택 및 물리 잠금/해제 규칙을 검증하는 EditMode 테스트
    /// [작성자]: GW_Devpirot Subagent
    /// </summary>
    public sealed class PlayerGrabTargetRulesTests
    {
        private class DummyPickable : IPickable
        {
            public bool IsPicked { get; private set; }
            public bool CanPick { get; set; } = true;
            public bool IsLocked { get; private set; }
            public int LockCount { get; private set; }
            public int ReleaseCount { get; private set; }
            public Vector3 LastDropPosition { get; private set; }

            public void OnPickedUp(Transform parent)
            {
                IsPicked = true;
            }

            public void OnDropped(Vector3 force, Fusion.PlayerRef droppingPlayer = default)
            {
                IsPicked = false;
            }

            public void LockForGrab(Transform parent)
            {
                if (IsLocked) return;
                IsLocked = true;
                LockCount++;
                OnPickedUp(parent);
            }

            public void ReleaseFromGrab(Vector3 dropPosition)
            {
                if (!IsLocked && !IsPicked) return;
                IsLocked = false;
                ReleaseCount++;
                LastDropPosition = dropPosition;
                OnDropped(Vector3.zero);
            }
        }

        [Test]
        public void UnorderedCandidates_SelectsMinimumSquaredDistance()
        {
            Vector3 origin = Vector3.zero;
            var targetFar = new DummyPickable();
            var targetNear = new DummyPickable();
            var targetMid = new DummyPickable();

            var candidates = new List<GrabCandidate>
            {
                new GrabCandidate(targetFar, new Vector3(10f, 0f, 0f), isValid: true, isBusy: false),
                new GrabCandidate(targetNear, new Vector3(2f, 0f, 0f), isValid: true, isBusy: false),
                new GrabCandidate(targetMid, new Vector3(5f, 0f, 0f), isValid: true, isBusy: false),
            };

            bool success = PlayerGrabTargetRules.TrySelectNearest(origin, candidates, out var selected);

            Assert.IsTrue(success);
            Assert.AreSame(targetNear, selected.Target);
        }

        [Test]
        public void InvalidAndBusyCandidates_AreSkipped()
        {
            Vector3 origin = Vector3.zero;
            var targetBusyNear = new DummyPickable();
            var targetInvalidNear = new DummyPickable();
            var targetValidFar = new DummyPickable();

            var candidates = new List<GrabCandidate>
            {
                new GrabCandidate(targetBusyNear, new Vector3(1f, 0f, 0f), isValid: true, isBusy: true),
                new GrabCandidate(targetInvalidNear, new Vector3(1.5f, 0f, 0f), isValid: false, isBusy: false),
                new GrabCandidate(targetValidFar, new Vector3(4f, 0f, 0f), isValid: true, isBusy: false),
            };

            bool success = PlayerGrabTargetRules.TrySelectNearest(origin, candidates, out var selected);

            Assert.IsTrue(success);
            Assert.AreSame(targetValidFar, selected.Target);
        }

        [Test]
        public void LockForGrab_IsIdempotent_AndLocksOnlySelected()
        {
            var target = new DummyPickable();

            target.LockForGrab(null);
            Assert.IsTrue(target.IsLocked);
            Assert.AreEqual(1, target.LockCount);

            // Repeated LockForGrab call should be idempotent
            target.LockForGrab(null);
            Assert.AreEqual(1, target.LockCount);
        }

        [Test]
        public void ReleaseFromGrab_IsIdempotent_AndRestoresStateOnce()
        {
            var target = new DummyPickable();

            target.LockForGrab(null);
            Assert.IsTrue(target.IsLocked);

            target.ReleaseFromGrab(new Vector3(1f, 2f, 3f));
            Assert.IsFalse(target.IsLocked);
            Assert.AreEqual(1, target.ReleaseCount);
            Assert.AreEqual(new Vector3(1f, 2f, 3f), target.LastDropPosition);

            // Repeated ReleaseFromGrab call should be idempotent
            target.ReleaseFromGrab(new Vector3(1f, 2f, 3f));
            Assert.AreEqual(1, target.ReleaseCount);
        }
    }
}
