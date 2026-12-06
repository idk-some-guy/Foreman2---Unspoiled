using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace Foreman.Kit.Tests.Platform {
    public class TokenHashPinTests {
        private static class KitFiles {
            public static string Path(string relative) {
                var directory = new DirectoryInfo(AppContext.BaseDirectory);
                while (directory is not null && !File.Exists(System.IO.Path.Combine(directory.FullName, "Foreman.slnx")))
                    directory = directory.Parent;
                Assert.NotNull(directory);
                return System.IO.Path.Combine(directory.FullName, "src", "Foreman.Kit", relative);
            }

            public static string Sha256(string text) =>
                Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ReplaceLineEndings("\n"))));

            public static string WithoutKeys(string xml, params string[] keys) =>
                string.Join("\n", xml.ReplaceLineEndings("\n").Split('\n').Where(line => !keys.Any(key => line.Contains($"x:Key=\"{key}\""))));
        }

        [Theory]
        [InlineData("Themes/Tokens.Light.axaml", "153ded4496a5a3322b5c9b5ad5ea81929a84c9b95fdaad415c82310a85232b29")]
        [InlineData("Themes/Tokens.Dark.axaml", "bb33e04bc29c4d9ac81987dee94ddd6cf2c4c89871d4271cf81fca2d3a8b419c")]
        [InlineData("Motion.cs", "c3816f2c6b49933e6b944584e53a0e0fe4e31dedc662530fa22bc7c87e4aa655")]
        public void SharedTokenFilesAreUnchanged(string path, string sha256) =>
            Assert.Equal(sha256, KitFiles.Sha256(File.ReadAllText(KitFiles.Path(path))));

        [Fact]
        public void GlyphsAreUnchangedApartFromTheLinuxAdditions() =>
            Assert.Equal("2043cb696fba71a081cb4e74376f31f8c13c33e390d5b4f202f7896d7cafc514", KitFiles.Sha256(KitFiles.WithoutKeys(File.ReadAllText(KitFiles.Path("Themes/Glyphs.axaml")),
                "Kit.Glyph.Menu.20", "Kit.Glyph.Window.Maximize.20", "Kit.Glyph.Window.Restore.20", "Kit.Glyph.Clear.12", "Kit.Glyph.Clear.Knockout.12", "Kit.Glyph.Open.12")));
    }
}
