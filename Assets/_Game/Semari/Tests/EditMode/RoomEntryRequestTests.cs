using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    public sealed class RoomEntryRequestTests
    {
        [Test]
        public void UrlWithoutRoomCreatesAndValidRoomJoins()
        {
            Assert.IsTrue(RoomEntryRequest.TryParse("https://example.test/play", null, out var entry));
            Assert.AreEqual(RoomEntryKind.Create, entry.Kind);
            Assert.IsTrue(RoomEntryRequest.TryParse("https://example.test/play?room=a12", null, out entry));
            Assert.AreEqual(RoomEntryKind.Join, entry.Kind);
            Assert.AreEqual("A12", entry.RoomCode);
        }
        [Test]
        public void InvalidDuplicateAndEncodedCodesAreRejected()
        {
            Assert.IsFalse(RoomEntryRequest.TryParse("https://example.test/?room=A&room=B", null, out _));
            Assert.IsFalse(RoomEntryRequest.TryParse("https://example.test/?room=%2541", null, out _));
            Assert.IsFalse(RoomEntryRequest.TryParse("https://example.test/?room=1234567", null, out _));
            Assert.IsFalse(RoomEntryRequest.TryParse("/relative?room=A", null, out _));
        }
    }
}
