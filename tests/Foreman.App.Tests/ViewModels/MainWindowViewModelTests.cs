using Foreman.App.ViewModels;
using Foreman.Kit.Platform;
using System;
using Xunit;

namespace Foreman.App.Tests.ViewModels {
    public class MainWindowViewModelTests {
        [Fact]
        public void Constructor_DefaultsDocumentTitleToUntitled() {
            using IDisposable chrome = PlatformModifiers.UseIsMacOs(true);
            var vm = new MainWindowViewModel();

            Assert.Equal("Untitled", vm.DocumentTitle);
            Assert.Equal("", vm.EditedSuffix);
            Assert.Equal("Untitled", vm.WindowTitle);
        }

        [Theory]
        [InlineData(UiChrome.Kde, "Iron Plate Line [modified] — Foreman 2", "Iron Plate Line — Foreman 2")]
        [InlineData(UiChrome.Gnome, "Iron Plate Line — Foreman 2", "Iron Plate Line — Foreman 2")]
        public void WindowTitle_OnLinux_FollowsTheChromeTitlePattern(UiChrome which, string dirty, string clean) {
            using IDisposable chrome = Chrome.UseOverride(which, hostIsMac: false);
            var vm = new MainWindowViewModel { DocumentName = "Iron Plate Line" };
            Assert.Equal(clean, vm.WindowTitle);

            vm.IsDirty = true;
            Assert.Equal(dirty, vm.WindowTitle);
            Assert.Equal("Edited", vm.EditedSubtitle);

            vm.IsDirty = false;
            Assert.Equal(clean, vm.WindowTitle);
            Assert.Null(vm.EditedSubtitle);
        }

        [Fact]
        public void DocumentTitle_NoName_ShowsUntitled() {
            var vm = new MainWindowViewModel();

            vm.DocumentName = null;

            Assert.Equal("Untitled", vm.DocumentTitle);
        }

        [Fact]
        public void EditedSuffix_WhenDirty_ShowsEmDashEdited() {
            var vm = new MainWindowViewModel();

            vm.IsDirty = true;

            Assert.Equal(" — Edited", vm.EditedSuffix);
        }

        [Fact]
        public void EditedSuffix_WhenClean_IsEmpty() {
            var vm = new MainWindowViewModel();

            vm.IsDirty = false;

            Assert.Equal("", vm.EditedSuffix);
        }

        [Fact]
        public void WindowTitle_CombinesDocumentTitleAndEditedSuffix_TracksBothLive() {
            using IDisposable chrome = PlatformModifiers.UseIsMacOs(true);
            var vm = new MainWindowViewModel();

            vm.DocumentName = "Iron Plate Line";
            Assert.Equal("Iron Plate Line", vm.WindowTitle);

            vm.IsDirty = true;
            Assert.Equal("Iron Plate Line — Edited", vm.WindowTitle);

            vm.IsDirty = false;
            Assert.Equal("Iron Plate Line", vm.WindowTitle);
        }

        [Fact]
        public void VersionLabel_ReturnsAppVersionVersionedDisplay() {
            var vm = new MainWindowViewModel();

            Assert.Equal(AppVersion.VersionedDisplay, vm.VersionLabel);
        }

        [Fact]
        public void IsViewOptionsOpen_DefaultsToFalse() {
            var vm = new MainWindowViewModel();

            Assert.False(vm.IsViewOptionsOpen);
        }

        [Fact]
        public void ToggleViewOptionsCommand_Execute_TogglesIsViewOptionsOpen() {
            var vm = new MainWindowViewModel();

            vm.ToggleViewOptionsCommand.Execute(null);
            Assert.True(vm.IsViewOptionsOpen);

            vm.ToggleViewOptionsCommand.Execute(null);
            Assert.False(vm.IsViewOptionsOpen);
        }
    }
}
