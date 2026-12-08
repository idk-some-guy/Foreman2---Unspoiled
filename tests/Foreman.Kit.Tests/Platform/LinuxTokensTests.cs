using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Foreman.Kit.Appearance;
using Foreman.Kit.Tests.support;
using System;
using System.IO;
using System.Linq;
using Xunit;

namespace Foreman.Kit.Tests.Platform {
    public class LinuxTokensTests {
        private static IResourceDictionary LoadLinuxTokens() =>
            new ResourceInclude(new Uri("avares://Foreman.Kit/")) { Source = new Uri("avares://Foreman.Kit/Themes/Tokens.Linux.axaml") }.Loaded;

        [AvaloniaTheory]
        [InlineData("Foreman.Size.HeaderBar", 46.0)]
        [InlineData("Foreman.Size.WindowButton", 24.0)]
        [InlineData("Foreman.Size.WindowButtonGap", 12.0)]
        [InlineData("Foreman.Size.MenuBar", 26.0)]
        [InlineData("Foreman.Size.SpinButton", 22.0)]
        public void LinuxSizeTokens(string key, double expected) {
            Assert.True(LoadLinuxTokens().TryGetResource(key, null, out object? value), key);
            Assert.Equal(expected, Assert.IsType<double>(value));
        }

        [AvaloniaFact]
        public void MacAppHasNoHeaderBarTokenAndLinuxAppHas() {
            var app = Application.Current!;
            using var kit = new KitFixture();
            Assert.False(app.TryGetResource("Foreman.Size.HeaderBar", null, out _));
            var linux = new ResourceInclude(new Uri("avares://Foreman.Kit/")) { Source = new Uri("avares://Foreman.Kit/Themes/Tokens.Linux.axaml") };
            app.Resources.MergedDictionaries.Add(linux);
            try {
                Assert.True(app.TryGetResource("Foreman.Size.HeaderBar", null, out _));
            }
            finally {
                app.Resources.MergedDictionaries.Remove(linux);
            }
        }

        [AvaloniaTheory]
        [InlineData("Foreman.Size.HeaderBar", 46.0)]
        [InlineData("Foreman.Size.MenuBar", 26.0)]
        [InlineData("Foreman.Size.SpinButton", 22.0)]
        public void ScalingMultipliesTheScalingLinuxTokens(string key, double expected) {
            var app = Application.Current!;
            using var kit = new KitFixture();
            var linux = new ResourceInclude(new Uri("avares://Foreman.Kit/")) { Source = new Uri("avares://Foreman.Kit/Themes/Tokens.Linux.axaml") };
            app.Resources.MergedDictionaries.Add(linux);
            try {
                ScaleContract.Apply(1.5);
                Assert.True(app.TryGetResource(key, null, out object? value));
                Assert.Equal(expected * 1.5, Assert.IsType<double>(value));
                ScaleContract.Apply(1.5);
                app.TryGetResource("Foreman.Size.WindowButton", null, out object? fixedValue);
                Assert.Equal(24.0, Assert.IsType<double>(fixedValue));
            }
            finally {
                app.Resources.MergedDictionaries.Remove(linux);
                app.Resources.Remove(key);
            }
        }

        [AvaloniaTheory]
        [InlineData("Kit.Glyph.Menu.20", "M4,5.5 h12 M4,10 h12 M4,14.5 h12")]
        [InlineData("Kit.Glyph.Window.Maximize.20", "M5.5,5.5 h9 v9 h-9 Z")]
        [InlineData("Kit.Glyph.Window.Restore.20", "M4.5,7.5 h8 v8 h-8 Z M7.5,7.5 v-3 h8 v8 h-3")]
        [InlineData("Kit.Glyph.Clear.12", "M0.9,6 A5.1,5.1 0 1,1 11.1,6 A5.1,5.1 0 1,1 0.9,6 Z")]
        [InlineData("Kit.Glyph.Clear.Knockout.12", "M3.96,3.96 L8.04,8.04 M8.04,3.96 L3.96,8.04")]
        [InlineData("Kit.Glyph.Open.12", "M1.8,3.9 a0.9,0.9 0 0,1 0.9,-0.9 h1.8 l0.9,1.02 H9.6 a0.9,0.9 0 0,1 0.9,0.9 v3.78 A0.9,0.9 0 0,1 9.6,9.6 H2.7 A0.9,0.9 0 0,1 1.8,8.7 Z")]
        public void LinuxGlyphs(string key, string data) {
            var kit = new ResourceInclude(new Uri("avares://Foreman.Kit/")) { Source = new Uri("avares://Foreman.Kit/Themes/Glyphs.axaml") };
            Assert.True(kit.Loaded.TryGetResource(key, null, out object? value), key);
            Assert.Equal(Geometry.Parse(data).Bounds, Assert.IsAssignableFrom<Geometry>(value).Bounds);
            string file = File.ReadAllText(Path.Combine(SolutionRoot(), "src", "Foreman.Kit", "Themes", "Glyphs.axaml"));
            Assert.Contains($"<StreamGeometry x:Key=\"{key}\">{data}</StreamGeometry>", file);
        }

        private static string SolutionRoot() {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Foreman.slnx")))
                directory = directory.Parent;
            return directory!.FullName;
        }
    }
}
