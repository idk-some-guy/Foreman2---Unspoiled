using Foreman.App.Platform.Linux;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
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

        [Fact]
        public void PathsReceivedWhileDraining_AreDeliveredAfterTheQueuedOnes() {
            var order = new List<string>();
            using var draining = new ManualResetEventSlim();
            using var resume = new ManualResetEventSlim();
            var buffer = new HandOffBuffer(paths => {
                order.Add(paths[0]);
                if (paths[0] == "first") {
                    draining.Set();
                    resume.Wait();
                }
            });
            buffer.Receive(["first"]);
            buffer.Receive(["second"]);

            var drain = new Thread(buffer.MarkReady);
            drain.Start();
            draining.Wait(TestContext.Current.CancellationToken);
            var late = new Thread(() => buffer.Receive(["late"]));
            late.Start();
            Thread.Sleep(50);
            resume.Set();
            drain.Join();
            late.Join();

            Assert.Equal(["first", "second", "late"], order);
        }
    }
}
