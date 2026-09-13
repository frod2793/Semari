using UnityEngine;

namespace GW_Devpirot.Systems.Audio
{
    /// <summary>
    /// [기능]: 게임 내 인게임/메인 테마 오디오 재생 및 볼륨 설정을 통합 관제하는 서비스 인터페이스입니다.
    /// [작성자]: GW_Devpirot Audio Sub-agent
    /// </summary>
    public interface IGameAudioService
    {
        /// <summary>발소리 SFX 재생</summary>
        void PlayFootstep(Vector3 position);

        /// <summary>아이템 습득 SFX 재생</summary>
        void PlayPickup(Vector3 position);

        /// <summary>아이템 가방 보관 SFX 재생</summary>
        void PlayBagStore(Vector3 position);

        /// <summary>이모지 카드 부착 SFX (3종 랜덤) 재생</summary>
        void PlayEmojiAttach(Vector3 position);

        /// <summary>메인 테마 BGM 재생 (반복 재생, 중복 진입 시 재사용)</summary>
        void PlayMainTheme();

        /// <summary>메인 테마 BGM 정지</summary>
        void StopMainTheme();

        /// <summary>스테이지 개별 BGM 재생 (반복 재생, null 시 no-op, 중복 진입 시 재사용)</summary>
        void PlayStageBgm();

        /// <summary>오디오 볼륨 설정 적용</summary>
        void ApplySettings(AudioSettingsDTO settings);
    }
}
