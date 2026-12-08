using System;
using System.IO;

namespace Foreman.App.Platform.Linux {
    public static class XdgPaths {
        private const string DocumentsKey = "XDG_DOCUMENTS_DIR";

        public static string DocumentsRoot(Func<string, string?> env, string home, Func<string, string?> readFile) {
            string configHome = env("XDG_CONFIG_HOME") is { Length: > 0 } cfg ? cfg : Path.Combine(home, ".config");
            if (readFile(Path.Combine(configHome, "user-dirs.dirs")) is { } text && FromUserDirs(text, home) is { } fromFile)
                return fromFile;
            if (env(DocumentsKey) is { Length: > 0 } fromEnv)
                return fromEnv;
            return Path.Combine(home, "Documents");
        }

        public static string StateDirectory(Func<string, string?> env, string home) =>
            Path.Combine(env("XDG_STATE_HOME") is { Length: > 0 } state ? state : Path.Combine(home, ".local", "state"), "Foreman");

        private static string? FromUserDirs(string text, string home) {
            string? found = null;
            foreach (string raw in text.Split('\n')) {
                string line = raw.Trim();
                if (line.StartsWith('#') || !line.StartsWith(DocumentsKey + "=", StringComparison.Ordinal))
                    continue;
                string value = line[(DocumentsKey.Length + 1)..].Trim().Trim('"');
                if (value.StartsWith("$HOME", StringComparison.Ordinal) && (value.Length == "$HOME".Length || value["$HOME".Length] == '/'))
                    value = home + value["$HOME".Length..];
                value = value.Length > 1 ? value.TrimEnd('/') : value;
                found = value.StartsWith('/') && value != home ? value : null;
            }
            return found;
        }
    }
}
