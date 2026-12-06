using Xunit;

namespace Foreman.App.Tests.support {
    [CollectionDefinition(Name, DisableParallelization = true)]
    public class ScaleTestGroup {
        internal const string Name = "WindowScaler tests";
    }
}
