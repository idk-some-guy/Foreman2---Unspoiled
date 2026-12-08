using System;
using System.Threading.Tasks;
using Tmds.DBus.Protocol;

namespace Foreman.Kit.Platform.Linux {
    public sealed class DBusPortalSettings : IPortalSettings, IAsyncDisposable {
        private const string Destination = "org.freedesktop.portal.Desktop";
        private const string PortalPath = "/org/freedesktop/portal/desktop";
        private const string Interface = "org.freedesktop.portal.Settings";

        private readonly DBusConnection connection;
        private IDisposable? subscription;

        private DBusPortalSettings(DBusConnection connection) => this.connection = connection;

        public event Action<string, string, object?>? SettingChanged;

        public static async Task<DBusPortalSettings?> TryConnectAsync() {
            if (DBusAddress.Session is not { Length: > 0 } address)
                return null;
            var connection = new DBusConnection(address);
            try {
                await connection.ConnectAsync().ConfigureAwait(false);
                var settings = new DBusPortalSettings(connection);
                await settings.WatchAsync().ConfigureAwait(false);
                return settings;
            } catch (Exception) {
                connection.Dispose();
                return null;
            }
        }

        public async Task<object?> ReadOneAsync(string settingsNamespace, string key) {
            try {
                MessageBuffer request;
                using (MessageWriter writer = connection.GetMessageWriter()) {
                    writer.WriteMethodCallHeader(Destination, PortalPath, Interface, "ss", "ReadOne");
                    writer.WriteString(settingsNamespace);
                    writer.WriteString(key);
                    request = writer.CreateMessage();
                }
                return await connection.CallMethodAsync(request, (Message message, object? _) => message.GetBodyReader().ReadVariantValue()).ConfigureAwait(false) is { } value
                    ? Unwrap(value)
                    : null;
            } catch (Exception) {
                return null;
            }
        }

        public ValueTask DisposeAsync() {
            subscription?.Dispose();
            connection.Dispose();
            return ValueTask.CompletedTask;
        }

        private async Task WatchAsync() {
            var rule = new MatchRule { Type = MessageType.Signal, Interface = Interface, Member = "SettingChanged", Path = PortalPath };
            subscription = await connection.AddMatchAsync(rule,
                (Message message, object? _) => {
                    Reader reader = message.GetBodyReader();
                    return (reader.ReadString(), reader.ReadString(), reader.ReadVariantValue());
                },
                (Notification<(string, string, VariantValue)> notification) => {
                    if (notification.HasValue)
                        SettingChanged?.Invoke(notification.Value.Item1, notification.Value.Item2, Unwrap(notification.Value.Item3));
                },
                emitOnCapturedContext: false, ObserverFlags.None, null).ConfigureAwait(false);
        }

        private static object? Unwrap(VariantValue value) => value.Type switch {
            VariantValueType.String => value.GetString(),
            VariantValueType.Bool => value.GetBool(),
            VariantValueType.Int32 => value.GetInt32(),
            VariantValueType.UInt32 => value.GetUInt32(),
            VariantValueType.Double => value.GetDouble(),
            VariantValueType.Variant => Unwrap(value.GetVariantValue()),
            _ => null,
        };
    }
}
