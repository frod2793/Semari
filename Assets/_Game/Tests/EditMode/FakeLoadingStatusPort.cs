using System;
using Semari.Core.Domain;
using Semari.Core.Ports;
namespace Semari.Tests.EditMode
{
    public sealed class FakeLoadingStatusPort : ILoadingStatusPort
    {
        public LoadingStatus Current { get; private set; }
        public event Action<LoadingStatus> Changed;
        public void Publish(LoadingStatus value) { Current = value; Changed?.Invoke(value); }
    }
}
