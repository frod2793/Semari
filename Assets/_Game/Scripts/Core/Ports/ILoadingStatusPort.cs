using System;
using Semari.Core.Domain;

namespace Semari.Core.Ports
{
    /// <summary>[기능]: 세대별 로딩 상태를 관측한다. [작성자]: 윤승종</summary>
    public interface ILoadingStatusPort
    {
        LoadingStatus Current { get; }

        event Action<LoadingStatus> Changed;
    }
}
