using Foreman.Kit.Platform;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Foreman.App.Platform.Linux {
    public static class LinuxIssueInfo {
        private sealed record Sources(Func<string, string?> Env, Func<string?> OsRelease);

        private static readonly AsyncLocal<Sources?> overridden = new();

        public static string Describe(string version, Func<string, string?> env, string? osRelease, string arch, UiChrome chrome) {
            string os = Field(osRelease, "PRETTY_NAME") ?? Field(osRelease, "NAME") ?? "unknown";
            string desktop = Present(env("XDG_CURRENT_DESKTOP"));
            string session = Present(env("XDG_SESSION_TYPE"));
            return $"Foreman 2 {version} · Linux {os} · {desktop} · {session} · {arch} · chrome {chrome.ToString().ToLowerInvariant()}";
        }

        internal static string Current(string version, UiChrome chrome) {
            Sources sources = overridden.Value ?? new Sources(Environment.GetEnvironmentVariable, ReadOsRelease);
            return Describe(version, sources.Env, sources.OsRelease(), RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant(), chrome);
        }

        internal static IDisposable UseSources(Func<string, string?> env, Func<string?> osRelease) {
            Sources? previous = overridden.Value;
            overridden.Value = new Sources(env, osRelease);
            return new Restorer(previous);
        }

        private static string? ReadOsRelease() {
            foreach (string path in new[] { "/etc/os-release", "/usr/lib/os-release" }) {
                try {
                    if (File.Exists(path))
                        return File.ReadAllText(path);
                } catch (IOException) {
                } catch (UnauthorizedAccessException) {
                }
            }
            return null;
        }

        private static string Present(string? value) => string.IsNullOrWhiteSpace(value) ? "unknown" : value.Trim();

        private static string? Field(string? osRelease, string key) {
            if (osRelease is null)
                return null;
            foreach (string line in osRelease.Split('\n')) {
                string trimmed = line.Trim();
                if (!trimmed.StartsWith(key + "=", StringComparison.Ordinal))
                    continue;
                string value = trimmed[(key.Length + 1)..].Trim().Trim('"', '\'');
                return value.Length > 0 ? value : null;
            }
            return null;
        }

        private sealed class Restorer(Sources? previous) : IDisposable {
            public void Dispose() => overridden.Value = previous;
        }
    }
}
