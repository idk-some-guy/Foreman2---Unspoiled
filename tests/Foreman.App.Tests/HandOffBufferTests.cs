using Foreman.App.Platform.Linux;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Foreman.App.Tests {
    public sealed class HandOffBufferTests {
        private readonly List<string> delivered = [];

        private HandOffBuffer Buffer() => new(paths => delivered.AddRange(paths));

        [Fact]
        public void PathsReceivedBeforeReady_AreDeliveredInOrderExactlyOnce() {
            HandOffBuffer buffer = Buffer();
            buffer.Receive(["/tmp/a.fjson", "/tmp/b.fjson"]);
            buffer.Receive(["/tmp/c.fjson"]);
            Assert.Empty(delivered);

            buffer.MarkReady();
            buffer.MarkReady();

            Assert.Equal(["/tmp/a.fjson", "/tmp/b.fjson", "/tmp/c.fjson"], delivered);
        }

        [Fact]
        public void PathsReceivedAfterReady_AreDeliveredAtOnce() {
            HandOffBuffer buffer = Buffer();
            buffer.MarkReady();

            buffer.Receive(["/tmp/a.fjson"]);

            Assert.Equal(["/tmp/a.fjson"], delivered);
        }

        [Fact]
        public void EmptyMessagesAreKeptSoTheWindowStillRaises() {
            var batches = new List<int>();
            var buffer = new HandOffBuffer(paths => batches.Add(paths.Count));
            buffer.Receive([]);
            buffer.Receive(["/tmp/a.fjson"]);

            buffer.MarkReady();

            Assert.Equal([0, 1], batches.ToArray().AsEnumerable());
        }
    }
}
