using System;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Presentation.Lobby
{
    /// <summary>[기능]: Root 수명의 로딩 상태를 화면에 전달한다. [작성자]: 윤승종</summary>
    public sealed class LoadingOverlayViewModel : IDisposable
    {
        private readonly ILoadingStatusPort m_port;
        public event Action<LoadingStatus> Changed;
        public LoadingStatus Current => m_port.Current;

        public LoadingOverlayViewModel(ILoadingStatusPort port)
        {
            m_port = port;
            m_port.Changed += OnChanged;
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void OnChanged(LoadingStatus status) => Changed?.Invoke(status);
        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        public void Dispose()
        {
            m_port.Changed -= OnChanged;
            Changed = null;
        }
    }
}
