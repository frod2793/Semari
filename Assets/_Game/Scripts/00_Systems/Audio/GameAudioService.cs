using System;
using UnityEngine;

namespace GW_Devpirot.Systems.Audio
{
    /// <summary>
    /// [기능]: 인게임 SFX/BGM 오디오 재생 및 볼륨 컨트롤 서비스 구현체입니다.
    /// [작성자]: GW_Devpirot Audio Sub-agent
    /// </summary>
    public class GameAudioService : IGameAudioService, IDisposable
    {
        #region 내부 필드
        private readonly GameAudioCatalog m_catalog;
        private GameSettingsManager m_settingsManager;

        private readonly GameObject m_audioRootObject;
        private readonly AudioSource m_bgmSource;
        private readonly AudioSource m_sfxSource;

        private float m_masterVolume = 1.0f;
        private float m_bgmVolume = 0.8f;
        private float m_sfxVolume = 0.8f;

        private bool m_isDisposed;
        #endregion

        #region 프로퍼티
        public float EffectiveBgmVolume => Mathf.Clamp01(m_masterVolume) * Mathf.Clamp01(m_bgmVolume);
        public float EffectiveSfxVolume => Mathf.Clamp01(m_masterVolume) * Mathf.Clamp01(m_sfxVolume);
        public bool IsMainThemePlaying => m_bgmSource != null && m_bgmSource.isPlaying && m_catalog != null && m_bgmSource.clip == m_catalog.MainTheme;
        public bool IsStageBgmPlaying => m_bgmSource != null && m_bgmSource.isPlaying && m_catalog != null && m_catalog.StageBgm != null && m_bgmSource.clip == m_catalog.StageBgm;
        public AudioSource OwnedSfxSource => m_sfxSource;
        public AudioSource OwnedBgmSource => m_bgmSource;
        public GameSettingsManager AttachedSettingsManager => m_settingsManager;
        #endregion

        #region 생성자
        public GameAudioService(GameAudioCatalog catalog, GameSettingsManager settingsManager = null)
        {
            m_catalog = catalog;

            m_audioRootObject = new GameObject("[GameAudioService_AudioRoot]");
            if (Application.isPlaying)
            {
                UnityEngine.Object.DontDestroyOnLoad(m_audioRootObject);
            }

            m_bgmSource = m_audioRootObject.AddComponent<AudioSource>();
            m_bgmSource.loop = true;
            m_bgmSource.playOnAwake = false;

            m_sfxSource = m_audioRootObject.AddComponent<AudioSource>();
            m_sfxSource.loop = false;
            m_sfxSource.playOnAwake = false;

            AttachSettings(settingsManager);
        }
        #endregion

        #region 설정 연결 메서드
        /// <summary>
        /// [기능]: GameSettingsManager를 서비스에 연결하고 구독을 갱신합니다 (멱등적 연결).
        /// </summary>
        public void AttachSettings(GameSettingsManager settingsManager)
        {
            if (m_settingsManager == settingsManager && settingsManager != null)
            {
                ApplySettings(settingsManager.Audio);
                return;
            }

            if (m_settingsManager != null)
            {
                m_settingsManager.OnSettingsChanged -= HandleSettingsChanged;
            }

            m_settingsManager = settingsManager;

            if (m_settingsManager != null)
            {
                m_settingsManager.OnSettingsChanged += HandleSettingsChanged;
                ApplySettings(m_settingsManager.Audio);
            }
            else
            {
                UpdateVolumes();
            }
        }
        #endregion

        #region IGameAudioService 구현
        public void PlayFootstep(Vector3 position)
        {
            if (m_catalog == null || m_catalog.Footstep == null) return;
            PlaySfxClip(m_catalog.Footstep, position);
        }

        public void PlayPickup(Vector3 position)
        {
            if (m_catalog == null || m_catalog.Pickup == null) return;
            PlaySfxClip(m_catalog.Pickup, position);
        }

        public void PlayBagStore(Vector3 position)
        {
            if (m_catalog == null || m_catalog.BagStore == null) return;
            PlaySfxClip(m_catalog.BagStore, position);
        }

        public void PlayEmojiAttach(Vector3 position)
        {
            if (m_catalog == null || m_catalog.EmojiAttach == null || m_catalog.EmojiAttach.Count == 0) return;

            int count = m_catalog.EmojiAttach.Count;
            int randomIndex = UnityEngine.Random.Range(0, count);
            var clip = m_catalog.EmojiAttach[randomIndex];

            if (clip != null)
            {
                PlaySfxClip(clip, position);
            }
        }

        public void PlayMainTheme()
        {
            if (m_catalog == null || m_catalog.MainTheme == null) return;

            if (m_bgmSource.isPlaying && m_bgmSource.clip == m_catalog.MainTheme)
            {
                return;
            }

            m_bgmSource.clip = m_catalog.MainTheme;
            m_bgmSource.volume = EffectiveBgmVolume;
            m_bgmSource.Play();
        }

        public void StopMainTheme()
        {
            if (m_bgmSource != null && m_bgmSource.isPlaying)
            {
                m_bgmSource.Stop();
                m_bgmSource.clip = null;
            }
        }

        /// <summary>
        /// [기능]: 스테이지 개별 BGM을 재생합니다. StageBgm이 null이면 no-op이며, 기존 재생 중인 동일 clip은 재시작하지 않습니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void PlayStageBgm()
        {
            if (m_catalog == null || m_catalog.StageBgm == null) return;

            if (m_bgmSource.isPlaying && m_bgmSource.clip == m_catalog.StageBgm)
            {
                return;
            }

            m_bgmSource.clip = m_catalog.StageBgm;
            m_bgmSource.volume = EffectiveBgmVolume;
            m_bgmSource.Play();
        }

        public void ApplySettings(AudioSettingsDTO settings)
        {
            if (settings == null) return;

            m_masterVolume = Mathf.Clamp01(settings.MasterVolume);
            m_bgmVolume = Mathf.Clamp01(settings.BGMVolume);
            m_sfxVolume = Mathf.Clamp01(settings.SFXVolume);

            UpdateVolumes();
        }
        #endregion

        #region 내부 헬퍼 메서드
        private void HandleSettingsChanged()
        {
            if (m_settingsManager != null)
            {
                ApplySettings(m_settingsManager.Audio);
            }
        }

        private void UpdateVolumes()
        {
            if (m_bgmSource != null)
            {
                m_bgmSource.volume = EffectiveBgmVolume;
            }
            if (m_sfxSource != null)
            {
                m_sfxSource.volume = EffectiveSfxVolume;
            }
        }

        private void PlaySfxClip(AudioClip clip, Vector3 position)
        {
            if (clip == null || m_sfxSource == null) return;
            float volume = EffectiveSfxVolume;
            if (volume <= 0.001f) return;

            m_sfxSource.transform.position = position;
            m_sfxSource.PlayOneShot(clip, volume);
        }
        #endregion

        #region IDisposable 구현
        public void Dispose()
        {
            if (m_isDisposed) return;
            m_isDisposed = true;

            AttachSettings(null);

            StopMainTheme();

            if (m_audioRootObject != null)
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(m_audioRootObject);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(m_audioRootObject);
                }
            }
        }
        #endregion
    }
}
