using Avalonia;
using Avalonia.Headless;
using Foreman.App;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(Foreman.App.Tests.TestAppBuilder))]
//Parallel collections race Dispatcher's static UI-thread slot against each [AvaloniaFact]'s teardown/rebuild.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Foreman.App.Tests {
    public static class TestAppBuilder {
        public static AppBuilder BuildAvaloniaApp() =>
            AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
    }
}
