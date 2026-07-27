namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 가방 보관 입력의 release latch와 신규 press 허용 여부를 계산합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct BagStoreInputDecision
    {
        /// <summary>
        /// [기능]: 가방 보관 입력 판단 결과를 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public BagStoreInputDecision(bool releaseRequired, bool blockInput, bool allowStore)
        {
            ReleaseRequired = releaseRequired;
            BlockInput = blockInput;
            AllowStore = allowStore;
        }

        public bool ReleaseRequired { get; }
        public bool BlockInput { get; }
        public bool AllowStore { get; }
    }

    /// <summary>
    /// [기능]: 성공한 가방 보관 이후 B release 전까지 재입력을 차단합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class BagStoreInputGate
    {
        /// <summary>
        /// [기능]: 현재 B 입력과 edge 상태로 다음 가방 보관 입력 결정을 계산합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public static BagStoreInputDecision Evaluate(
            bool releaseRequired,
            bool isPressed,
            bool wasPressed)
        {
            if (releaseRequired)
            {
                if (isPressed)
                {
                    return new BagStoreInputDecision(true, true, false);
                }

                // 버튼을 떼는 순간 latch 해제 및 다음 press 허용
                return new BagStoreInputDecision(false, false, false);
            }

            return new BagStoreInputDecision(false, false, isPressed && wasPressed);
        }
    }
}
