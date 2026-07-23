using NUnit.Framework;
using GW_Devpirot.UI;

namespace GW_Devpirot.Tests
{
    [TestFixture]
    public class InteractionViewModelTests
    {
        /// <summary>
        /// [기능]: UpdateBagStoreHold 호출 시 진행도가 0~1 사이로 클램프되고 상태 및 타겟 아이템명이 올바르게 발행되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void UpdateBagStoreHold_ClampsProgressAndPublishesState()
        {
            var viewModel = new InteractionViewModel();

            bool holdingStatePublished = false;
            float progressPublished = -1f;
            string targetItemNamePublished = null;

            viewModel.OnBagStoreHoldingStateChanged += state => holdingStatePublished = state;
            viewModel.OnBagStoreHoldProgressChanged += progress => progressPublished = progress;
            viewModel.OnBagStoreTargetItemNameChanged += itemName => targetItemNamePublished = itemName;

            // 1. Progress > 1.0 검증 (1.0으로 클램프)
            viewModel.UpdateBagStoreHold(true, 1.5f, "GoldenStatue");

            Assert.IsTrue(viewModel.IsBagStoreHolding);
            Assert.AreEqual(1.0f, viewModel.BagStoreHoldProgress, 0.0001f);
            Assert.AreEqual("GoldenStatue", viewModel.BagStoreTargetItemName);

            Assert.IsTrue(holdingStatePublished);
            Assert.AreEqual(1.0f, progressPublished, 0.0001f);
            Assert.AreEqual("GoldenStatue", targetItemNamePublished);

            // 2. Progress < 0.0 검증 (0.0으로 클램프)
            viewModel.UpdateBagStoreHold(false, -0.5f, string.Empty);

            Assert.IsFalse(viewModel.IsBagStoreHolding);
            Assert.AreEqual(0.0f, viewModel.BagStoreHoldProgress, 0.0001f);
            Assert.AreEqual(string.Empty, viewModel.BagStoreTargetItemName);

            Assert.IsFalse(holdingStatePublished);
            Assert.AreEqual(0.0f, progressPublished, 0.0001f);
            Assert.AreEqual(string.Empty, targetItemNamePublished);
        }
    }
}
