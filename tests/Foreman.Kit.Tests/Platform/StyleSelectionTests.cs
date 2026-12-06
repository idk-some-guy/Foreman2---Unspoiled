using Foreman.Kit.Platform;
using System;
using System.Linq;
using System.Reflection;
using Xunit;

namespace Foreman.Kit.Tests.Platform {
    public sealed class StyleSelectionTests {
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        [Fact]
        public void NoPublicKitTypeOutsidePlatformTakesAUiChrome() {
            string[] offenders = [.. typeof(UiChrome).Assembly.GetExportedTypes()
                .Where(t => t.Namespace != typeof(UiChrome).Namespace)
                .SelectMany(Exposures)];

            Assert.Empty(offenders);
        }

        private static string[] Exposures(Type type) {
            Type chrome = typeof(UiChrome);
            return [
                .. type.GetProperties(All).Where(p => p.PropertyType == chrome && Visible(p.GetMethod ?? p.SetMethod)).Select(p => $"{type.FullName}.{p.Name}"),
                .. type.GetConstructors(All).Where(c => Visible(c) && c.GetParameters().Any(p => p.ParameterType == chrome)).Select(_ => $"{type.FullName}..ctor"),
                .. type.GetMethods(All).Where(m => Visible(m) && (m.ReturnType == chrome || m.GetParameters().Any(p => p.ParameterType == chrome))).Select(m => $"{type.FullName}.{m.Name}"),
            ];
        }

        private static bool Visible(MethodBase? method) => method is { IsPublic: true } or { IsFamily: true } or { IsFamilyOrAssembly: true };
    }
}
