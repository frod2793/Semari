using System;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Presentation.Lobby
{
    /// <summary>[기능]: 확정 로스터와 개인 클리어 기록으로 스테이지 행을 구성한다. [작성자]: 윤승종</summary>
    public sealed class StageSelectionViewModel : IDisposable
    {
        private readonly ILobbyPort m_lobby;
        private readonly ILobbyUiPort m_ui;
        private readonly ILocalUiStatePort m_local;
        private readonly StageCatalog m_catalog = new StageCatalog();
        public event Action Changed;
        public StageCatalog Catalog => m_catalog;
        public LobbySnapshot Snapshot => m_lobby.Current;
        /// <summary>[기능]: 확정 스냅샷의 로컬 투표를 표시할 식별자를 읽는다. [작성자]: 윤승종</summary>
        public int LocalPlayerId => m_lobby.LocalPlayerId;

        public StageSelectionViewModel(ILobbyPort lobby, ILobbyUiPort ui, ILocalUiStatePort local)
        {
            m_lobby = lobby;
            m_ui = ui;
            m_local = local;
            m_lobby.LobbyChanged += OnLobbyChanged;
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        public bool HasCleared(ushort id) => m_local.HasCleared(id);
        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        public void SelectStage(ushort id)
        {
            if (m_lobby.Current.Stage == LobbyStage.StageSelection && m_catalog.TryGet(id, out StageDefinition stage) && stage.IsPlayable)
            {
                m_ui.RequestStageVote(id);
            }
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void OnLobbyChanged(LobbySnapshot snapshot) => Changed?.Invoke();
        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        public void Dispose()
        {
            m_lobby.LobbyChanged -= OnLobbyChanged;
            Changed = null;
        }
    }
}
