using Avalonia.Headless.XUnit;
using Foreman.App.Services;
using Foreman.App.Tests.support;
using System;
using Xunit;

namespace Foreman.App.Tests.Theming {
    [Collection(ScaleTestGroup.Name)]
    public class ScaleGuardTests : IDisposable {
        public void Dispose() {
            WindowScaler.SetScale(1.0);
            GC.SuppressFinalize(this);
        }

        [AvaloniaFact]
        public void AssertDefault_AtDefaultScale_Passes() {
            WindowScaler.SetScale(1.0);
            ScaleGuard.AssertDefault();
        }

        [AvaloniaFact]
        public void AssertDefault_AtNonDefaultScale_Fails() {
            WindowScaler.SetScale(1.5);

            Exception? ex = Record.Exception(ScaleGuard.AssertDefault);

            Assert.NotNull(ex);
        }
    }
}
