using Fusion;

namespace GW_Devpirot.Data
{
    /// <summary>
    /// [기능]: 미션의 구성 요소(장소, 대상, 행동, 제약 중 하나)를 담는 데이터 구조체입니다.
    /// [설명]: RPC를 통해 전송 가능하도록 INetworkStruct를 상속받습니다.
    /// </summary>
    public struct MissionComponentDTO : INetworkStruct
    {
        public EMissionPlace Place;
        public EMissionTarget Target;
        public EMissionBehavior Behavior;
        public EMissionConstraint Constraint;

        /// <summary>
        /// [설명]: {0}에 들어갈 상세 정보 (플레이어 ID, 오브젝트 이름, 시간 값 등)
        /// </summary>
        public NetworkString<_32> DetailData;

        /// <summary>
        /// [설명]: 이 DTO가 어떤 카테고리의 정보인지 확인하기 위한 헬퍼
        /// </summary>
        public bool IsValid => Place != EMissionPlace.None || 
                              Target != EMissionTarget.None || 
                              Behavior != EMissionBehavior.None || 
                              Constraint != EMissionConstraint.None;
    }
}
