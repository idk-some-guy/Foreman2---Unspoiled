using Foreman.DataCaching;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Foreman.App.Platform.Linux {
    public sealed class SingleInstance : IDisposable {
        private const string SocketName = "io.idksome.foreman2.unspoilt.sock";
        private static readonly byte[] Ack = [1];
        private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);
        private static readonly TimeSpan IoTimeout = TimeSpan.FromSeconds(2);

        private readonly Socket listener;
        private readonly string socketPath;
        private readonly Action<IReadOnlyList<string>> onPaths;
        private readonly Thread acceptThread;
        private int disposed;

        private SingleInstance(Socket listener, string socketPath, Action<IReadOnlyList<string>> onPaths) {
            this.listener = listener;
            this.socketPath = socketPath;
            this.onPaths = onPaths;
            acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "Foreman single instance" };
        }

        public static string? SocketPath(Func<string, string?> env) =>
            env("XDG_RUNTIME_DIR") is { Length: > 0 } runtimeDir ? Path.Combine(runtimeDir, SocketName) : null;

        public static bool TrySend(string socketPath, IReadOnlyList<string> absolutePaths) {
            try {
                using var client = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified) {
                    SendTimeout = (int)IoTimeout.TotalMilliseconds,
                    ReceiveTimeout = (int)IoTimeout.TotalMilliseconds,
                };
                client.Connect(new UnixDomainSocketEndPoint(socketPath));
                client.Send(Encoding.UTF8.GetBytes(string.Join('\n', absolutePaths) + '\n'));
                client.Shutdown(SocketShutdown.Send);
                return client.Receive(new byte[1]) == 1;
            } catch (Exception ex) when (ex is SocketException or IOException or ArgumentException or ObjectDisposedException) {
                return false;
            }
        }

        public static SingleInstance? Listen(string socketPath, Action<IReadOnlyList<string>> onPaths) {
            if (File.Exists(socketPath)) {
                if (Probe(socketPath))
                    return null;
                try {
                    File.Delete(socketPath);
                } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
                    return null;
                }
            }
            Socket? socket = null;
            try {
                socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                socket.Bind(new UnixDomainSocketEndPoint(socketPath));
                socket.Listen(8);
            } catch (Exception ex) when (ex is SocketException or ArgumentException) {
                socket?.Dispose();
                return null;
            }
            var instance = new SingleInstance(socket, socketPath, onPaths);
            instance.acceptThread.Start();
            return instance;
        }

        public void Dispose() {
            if (Interlocked.Exchange(ref disposed, 1) == 1)
                return;
            acceptThread.Join(PollInterval * 4);
            listener.Dispose();
            try {
                File.Delete(socketPath);
            } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
            }
        }

        private static bool Probe(string socketPath) {
            try {
                using var probe = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                probe.Connect(new UnixDomainSocketEndPoint(socketPath));
                return true;
            } catch (SocketException) {
                return false;
            }
        }

        private void AcceptLoop() {
            while (Volatile.Read(ref disposed) == 0) {
                try {
                    if (!listener.Poll(PollInterval, SelectMode.SelectRead))
                        continue;
                    using Socket connection = listener.Accept();
                    connection.ReceiveTimeout = (int)IoTimeout.TotalMilliseconds;
                    if (ReadMessage(connection) is not { } paths)
                        continue;
                    connection.Send(Ack);
                    try {
                        onPaths(paths);
                    } catch (Exception ex) {
                        ErrorLogging.LogException(ex, "Handing off launch files failed");
                    }
                } catch (Exception ex) when (ex is SocketException or ObjectDisposedException or IOException) {
                    if (Volatile.Read(ref disposed) != 0)
                        return;
                }
            }
        }

        private static List<string>? ReadMessage(Socket connection) {
            using var stream = new NetworkStream(connection, ownsSocket: false);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            string text = reader.ReadToEnd();
            if (text.Length == 0)
                return null;
            return [.. text.Split('\n').Where(line => line.Length > 0)];
        }
    }
}
