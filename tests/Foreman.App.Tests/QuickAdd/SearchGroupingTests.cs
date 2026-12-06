using Avalonia.Headless.XUnit;
using Foreman.App.Canvas;
using Foreman.App.Tests.support;
using Foreman.App.ViewModels;
using System;
using System.Linq;
using Xunit;
using DrawingPoint = System.Drawing.Point;

namespace Foreman.App.Tests.QuickAdd {
    public sealed class SearchGroupingTests {
        [AvaloniaFact]
        public void SearchingSulfuricOnSpaceAge_GroupsMatchesBySubgroup_InsteadOfOneResultsSection() {
            using ShellFixture shell = ShellFixture.OpenWithSpaceAge();
            shell.Window.OpenBrowser(new AddRequest(new DrawingPoint(0, 0), AddScope.Recipes, SeedText: "sulfuric"));
            AddBrowserViewModel vm = shell.BrowserVm;
            vm.ShowUnavailable = true;

            BrowserSection? fluidRecipes = vm.Sections.FirstOrDefault(s => s.Cells.Any(c => c.Candidate.Entry!.Name == "sulfuric-acid"));
            BrowserSection? rawMaterial = vm.Sections.FirstOrDefault(s => s.Cells.Any(c => c.Candidate.Entry!.Name == "carbon"));

            Assert.NotNull(fluidRecipes);
            Assert.NotNull(rawMaterial);
            Assert.NotSame(fluidRecipes, rawMaterial);
            Assert.NotEqual(fluidRecipes!.Title, rawMaterial!.Title);
            Assert.Equal("Intermediate products · Fluid recipes", fluidRecipes.Title, StringComparer.Ordinal);
            Assert.Equal("Intermediate products · Raw material", rawMaterial.Title, StringComparer.Ordinal);
        }
    }
}
