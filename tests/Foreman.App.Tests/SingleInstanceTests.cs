using Foreman.App.Platform.Linux;
using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Xunit;

namespace Foreman.App.Tests {
    public sealed class SingleInstanceTests : IDisposable {
        private readonly string runtimeDir = Path.Combine(Directory.Exists("/tmp") ? "/tmp" : Path.GetTempPath(), "fm" + Path.GetRandomFileName()[..6]);

        public SingleInstanceTests() => Directory.CreateDirectory(runtimeDir);

        public void Dispose() {
            if (Directory.Exists(runtimeDir))
                Directory.Delete(runtimeDir, recursive: true);
        }

        private string Socket => SingleInstance.SocketPath(name => name == "XDG_RUNTIME_DIR" ? runtimeDir : null)!;

        private sealed class Inbox : IDisposable {
            private readonly ManualResetEventSlim arrived = new();
            private IReadOnlyList<string> paths = [];

            public void Post(IReadOnlyList<string> received) {
                paths = received;
                arrived.Set();
            }

            public IReadOnlyList<string> Await() {
                Assert.True(arrived.Wait(TimeSpan.FromSeconds(30)), "No paths arrived.");
                return paths;
            }

            public void Dispose() => arrived.Dispose();
        }

        [Fact]
        public void SocketPath_JoinsTheRuntimeDirectoryWithTheBundleName() {
            string? path = SingleInstance.SocketPath(name => name == "XDG_RUNTIME_DIR" ? "/run/user/1000" : null);

            Assert.Equal("/run/user/1000/io.idksome.foreman2.unspoilt.sock", path);
        }

        [Fact]
        public void SocketPath_WithoutTheVariable_IsNull() {
            Assert.Null(SingleInstance.SocketPath(_ => null));
            Assert.Null(SingleInstance.SocketPath(_ => ""));
        }

        [Fact]
        public void Listener_ReceivesTheSentPaths() {
            using var inbox = new Inbox();
            using SingleInstance? listener = SingleInstance.Listen(Socket, inbox.Post);
            Assert.NotNull(listener);

            bool sent = SingleInstance.TrySend(Socket, ["/tmp/a b.fjson", "/tmp/c.fjson"]);

            Assert.True(sent);
            Assert.Equal(["/tmp/a b.fjson", "/tmp/c.fjson"], inbox.Await());
        }

        [Fact]
        public void Listener_ReceivesAnEmptyMessageAsNoPaths() {
            using var inbox = new Inbox();
            using SingleInstance? listener = SingleInstance.Listen(Socket, inbox.Post);

            Assert.True(SingleInstance.TrySend(Socket, []));

            Assert.Empty(inbox.Await());
        }

        [Fact]
        public void Listener_IgnoresAProbeThatConnectsAndCloses() {
            var calls = new List<IReadOnlyList<string>>();
            using var arrived = new ManualResetEventSlim();
            using SingleInstance? listener = SingleInstance.Listen(Socket, received => {
                lock (calls)
                    calls.Add(received);
                if (received.Count > 0)
                    arrived.Set();
            });
            using (var probe = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.Unix, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Unspecified)) {
                probe.Connect(new System.Net.Sockets.UnixDomainSocketEndPoint(Socket));
                probe.Shutdown(System.Net.Sockets.SocketShutdown.Send);
                Assert.Equal(0, probe.Receive(new byte[1]));
            }

            Assert.True(SingleInstance.TrySend(Socket, ["/tmp/a.fjson"]));

            Assert.True(arrived.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));
            lock (calls)
                Assert.Equal([["/tmp/a.fjson"]], calls);
        }

        [Fact]
        public void TrySend_WithNoListener_ReturnsFalse() {
            Assert.False(SingleInstance.TrySend(Socket, ["/tmp/a.fjson"]));
        }

        [Fact]
        public void TrySend_ToAListenerThatNeverAnswers_ReturnsFalse() {
            using var silent = new System.Net.Sockets.Socket(System.Net.Sockets.AddressFamily.Unix, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Unspecified);
            silent.Bind(new System.Net.Sockets.UnixDomainSocketEndPoint(Socket));
            silent.Listen(1);

            Assert.False(SingleInstance.TrySend(Socket, ["/tmp/a.fjson"]));
        }

        [Fact]
        public void TrySend_WithAPathThatCannotBeASocket_ReturnsFalseWithoutThrowing() {
            Assert.False(SingleInstance.TrySend(new string('x', 400), ["/tmp/a.fjson"]));
        }

        [Fact]
        public void StaleSocketIsReplaced() {
            File.WriteAllText(Socket, "");
            using var inbox = new Inbox();

            using SingleInstance? listener = SingleInstance.Listen(Socket, inbox.Post);

            Assert.NotNull(listener);
            Assert.True(SingleInstance.TrySend(Socket, ["/tmp/a.fjson"]));
            Assert.Equal(["/tmp/a.fjson"], inbox.Await());
        }

        [Fact]
        public void Listen_WhileAnotherInstanceListens_ReturnsNull() {
            using SingleInstance? first = SingleInstance.Listen(Socket, _ => { });

            using SingleInstance? second = SingleInstance.Listen(Socket, _ => { });

            Assert.NotNull(first);
            Assert.Null(second);
            Assert.True(File.Exists(Socket));
        }

        [Fact]
        public void Dispose_RemovesTheSocketFile() {
            SingleInstance? listener = SingleInstance.Listen(Socket, _ => { });
            Assert.True(File.Exists(Socket));

            listener!.Dispose();

            Assert.False(File.Exists(Socket));
            Assert.False(SingleInstance.TrySend(Socket, ["/tmp/a.fjson"]));
        }

        private string? Env(string name) => name == "XDG_RUNTIME_DIR" ? runtimeDir : null;

        [Fact]
        public void LaunchHandOff_WithARunningInstance_SendsTheAbsolutePathsAndReportsHandedOff() {
            using var inbox = new Inbox();
            using SingleInstance? running = SingleInstance.Listen(Socket, inbox.Post);
            string relative = Path.Combine("graphs", "a.fjson");

            using (Chrome.UseOverride(UiChrome.Kde, hostIsMac: false)) {
                bool handedOff = Program.TryHandOff(new ProgramArgs(false, [relative, "/tmp/b.fjson"]), Env, _ => { }, out SingleInstance? instance);

                Assert.True(handedOff);
                Assert.Null(instance);
            }

            Assert.Equal([Path.GetFullPath(relative), "/tmp/b.fjson"], inbox.Await());
        }

        [Fact]
        public void LaunchHandOff_WithNoRunningInstance_StartsListeningAndHandsLaterLaunchesOver() {
            using var inbox = new Inbox();
            using (Chrome.UseOverride(UiChrome.Kde, hostIsMac: false)) {
                bool handedOff = Program.TryHandOff(new ProgramArgs(false, []), Env, inbox.Post, out SingleInstance? instance);
                using SingleInstance? listening = instance;

                Assert.False(handedOff);
                Assert.NotNull(listening);
                Assert.True(SingleInstance.TrySend(Socket, ["/tmp/later.fjson"]));
                Assert.Equal(["/tmp/later.fjson"], inbox.Await());
            }
        }

        [Fact]
        public void LaunchHandOff_OnAMacHost_NeverTouchesTheSocket() {
            using (Chrome.UseOverride(UiChrome.Kde, hostIsMac: true)) {
                bool handedOff = Program.TryHandOff(new ProgramArgs(false, []), Env, _ => { }, out SingleInstance? instance);

                Assert.False(handedOff);
                Assert.Null(instance);
            }

            Assert.False(File.Exists(Socket));
        }

        [Fact]
        public void LaunchHandOff_WithoutARuntimeDirectory_ListensToNothing() {
            using (Chrome.UseOverride(UiChrome.Kde, hostIsMac: false)) {
                bool handedOff = Program.TryHandOff(new ProgramArgs(false, ["/tmp/a.fjson"]), _ => null, _ => { }, out SingleInstance? instance);

                Assert.False(handedOff);
                Assert.Null(instance);
            }
        }

        [Fact]
        public void LaunchHandOff_InGalleryMode_NeverTouchesTheSocket() {
            using (Chrome.UseOverride(UiChrome.Kde, hostIsMac: false)) {
                bool handedOff = Program.TryHandOff(new ProgramArgs(true, []), Env, _ => { }, out SingleInstance? instance);

                Assert.False(handedOff);
                Assert.Null(instance);
            }
        }
        [Fact]
        public void Prepare_HandsOffBeforeTouchingTheLog() {
            using var inbox = new Inbox();
            using SingleInstance? running = SingleInstance.Listen(Socket, inbox.Post);
            var steps = new List<string>();
            UiChrome before = Chrome.Current;
            using IDisposable scope = Chrome.UseOverride(UiChrome.Kde, hostIsMac: false);
            try {
                bool handedOff = Program.Prepare(["/tmp/a.fjson"], Env, false, () => steps.Add("paths"), () => steps.Add("clear"), steps.Add, _ => { }, out _, out SingleInstance? instance);

                Assert.True(handedOff);
                Assert.Null(instance);
                Assert.Equal(["paths"], steps);
                Assert.Equal(["/tmp/a.fjson"], inbox.Await());
            } finally {
                Chrome.SetCurrent(before);
            }
        }

        [Fact]
        public void Prepare_WithNoRunningInstance_SetsPathsThenClearsTheLogThenWritesTheIgnoredLines() {
            var steps = new List<string>();
            UiChrome before = Chrome.Current;
            using IDisposable scope = Chrome.UseOverride(UiChrome.Kde, hostIsMac: false);
            try {
                bool handedOff = Program.Prepare(["--chrome=nonsense", "/tmp/a.fjson"], Env, false, () => steps.Add("paths"), () => steps.Add("clear"), steps.Add, _ => { }, out ProgramArgs parsed, out SingleInstance? instance);
                using SingleInstance? listening = instance;

                Assert.False(handedOff);
                Assert.NotNull(listening);
                Assert.Equal(["/tmp/a.fjson"], parsed.Files);
                Assert.Equal(["paths", "clear", "Ignoring chrome override 'nonsense'."], steps);
            } finally {
                Chrome.SetCurrent(before);
            }
        }

        [Fact]
        public void Prepare_OnAMacHost_LeavesThePathsAlone() {
            var steps = new List<string>();
            UiChrome before = Chrome.Current;
            using IDisposable scope = Chrome.UseOverride(UiChrome.Mac, hostIsMac: true);
            try {
                bool handedOff = Program.Prepare([], Env, true, () => steps.Add("paths"), () => steps.Add("clear"), steps.Add, _ => { }, out _, out _);

                Assert.False(handedOff);
                Assert.Equal(["clear"], steps);
            } finally {
                Chrome.SetCurrent(before);
            }
        }
    }
}
