using System;
using System.IO;
using Foreman.App.Platform.Linux;
using Foreman.App.Tests.support;
using Xunit;

namespace Foreman.App.Tests.Platform {
    [Collection(ScaleTestGroup.Name)]
    public class XdgPathsTests {
        [Theory]
        [InlineData("XDG_DOCUMENTS_DIR=\"$HOME/Dokumente\"\n", null, "/home/u/Dokumente")]
        [InlineData(null, null, "/home/u/Documents")]
        [InlineData("# comment\nXDG_DOCUMENTS_DIR=\"$HOME/Docs\"  \n", null, "/home/u/Docs")]
        [InlineData("XDG_DOCUMENTS_DIR=\"$HOME/\"\n", "/env/docs", "/env/docs")]
        [InlineData("XDG_DOCUMENTS_DIR=\"$HOME/Dok\"\n", "/env/docs", "/home/u/Dok")]
        [InlineData(null, "/env/docs", "/env/docs")]
        [InlineData(null, "", "/home/u/Documents")]
        [InlineData("XDG_DOCUMENTS_DIR=\"/data/papers\"\n", null, "/data/papers")]
        [InlineData("XDG_DESKTOP_DIR=\"$HOME/Desktop\"\n", null, "/home/u/Documents")]
        [InlineData("XDG_DOCUMENTS_DIR=\"$HOME/\"\n", null, "/home/u/Documents")]
        [InlineData("\n# c\n\nXDG_DOCUMENTS_DIR=\"relative/docs\"\n", null, "/home/u/Documents")]
        [InlineData("XDG_DOCUMENTS_DIR=\"$HOME/Dok\"\nXDG_DESKTOP_DIR=\"$HOME/Desktop\"\r\n", null, "/home/u/Dok")]
        [InlineData("XDG_DOCUMENTS_DIR=\"$HOMEX/Docs\"\n", null, "/home/u/Documents")]
        public void DocumentsRoot(string? userDirs, string? envDocs, string expected) =>
            Assert.Equal(expected, XdgPaths.DocumentsRoot(k => k == "XDG_DOCUMENTS_DIR" ? envDocs : null, "/home/u",
                path => path == "/home/u/.config/user-dirs.dirs" ? userDirs : null));

        [Fact]
        public void UserDirsFollowsXdgConfigHome() =>
            Assert.Equal("/home/u/Dok", XdgPaths.DocumentsRoot(k => k == "XDG_CONFIG_HOME" ? "/cfg" : null, "/home/u",
                p => p == "/cfg/user-dirs.dirs" ? "XDG_DOCUMENTS_DIR=\"$HOME/Dok\"\n" : null));

        [Fact]
        public void LogUnderStateHome() {
            Assert.Equal("/state/Foreman", XdgPaths.StateDirectory(k => k == "XDG_STATE_HOME" ? "/state" : null, "/home/u"));
            Assert.Equal("/home/u/.local/state/Foreman", XdgPaths.StateDirectory(_ => null, "/home/u"));
        }

        [Fact]
        public void ApplyLinuxPaths_MovesGraphsAndTheLog_LeavesUserDataAlone() {
            string root = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            string state = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            string userData = AppPaths.UserDataDirectory;
            try {
                Program.ApplyLinuxPaths(k => k == "XDG_STATE_HOME" ? state : null, "/home/u",
                    p => p == "/home/u/.config/user-dirs.dirs" ? $"XDG_DOCUMENTS_DIR=\"{root}\"\n" : null);

                Assert.Equal(Path.Combine(root, "Foreman", "Saved Graphs"), AppPaths.SavedGraphsDirectory);
                Assert.Equal(Path.Combine(state, "Foreman", "errorlog.txt"), Foreman.DataCaching.ErrorLogging.LogFilePath);
                Assert.Equal(userData, AppPaths.UserDataDirectory);
            } finally {
                AppPaths.SetDocumentsRoot(null);
                Foreman.DataCaching.ErrorLogging.SetDefaultLogDirectory(null);
            }
        }
    }
}
