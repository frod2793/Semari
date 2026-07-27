using System.Collections.Generic;
using UnityEngine;

namespace GW_Devpirot.Systems.Audio
{
    /// <summary>
    /// [기능]: 인게임/메인 테마 오디오 클립 데이터 카탈로그 ScriptableObject입니다.
    /// [작성자]: GW_Devpirot Audio Sub-agent
    /// </summary>
    [CreateAssetMenu(fileName = "GameAudioCatalog", menuName = "GW_Devpirot/Audio/GameAudioCatalog")]
    public class GameAudioCatalog : ScriptableObject
    {
        #region 에디터 설정 (Inspector)
        [Header("SFX Clips")]
        [SerializeField] private AudioClip m_footstep;
        [SerializeField] private AudioClip m_pickup;
        [SerializeField] private AudioClip m_bagStore;
        [SerializeField] private AudioClip[] m_emojiAttach = new AudioClip[3];

        [Header("BGM Clips")]
        [SerializeField] private AudioClip m_mainTheme;
        [SerializeField] private AudioClip m_stageBgm; // Null slot: "가챠 돌리는 중" 원본 미확정으로 null 유지
        #endregion

        #region 공개 프로퍼티
        public AudioClip Footstep
        {
            get => m_footstep;
            set => m_footstep = value;
        }

        public AudioClip Pickup
        {
            get => m_pickup;
            set => m_pickup = value;
        }

        public AudioClip BagStore
        {
            get => m_bagStore;
            set => m_bagStore = value;
        }

        public IReadOnlyList<AudioClip> EmojiAttach
        {
            get => m_emojiAttach;
        }

        public AudioClip MainTheme
        {
            get => m_mainTheme;
            set => m_mainTheme = value;
        }

        public AudioClip StageBgm
        {
            get => m_stageBgm;
            set => m_stageBgm = value;
        }
        #endregion

        #region 테스트 및 초기화 헬퍼
        public void SetEmojiAttachClips(AudioClip[] clips)
        {
            m_emojiAttach = clips != null ? (AudioClip[])clips.Clone() : new AudioClip[3];
        }
        #endregion
    }
}
