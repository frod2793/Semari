using System;
using Semari.Core.Domain;
using Semari.Core.Ports;
namespace Semari.Tests.EditMode
{
    public sealed class FakeEmojiPort : IEmojiPort
    {
        public int Count;
        public event Action<EmojiEvent> Received;
        public void RequestEmoji(EmojiKind kind) { Count++; }
        public void Publish(EmojiEvent value) => Received?.Invoke(value);
    }
}
