using Foreman.DataCaching;
using Foreman.Kit.Platform.Linux;
using System;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;

namespace Foreman.App.Tests.support {
    //Final-review C2: xUnit has no built-in assembly-initialize hook, so a module initializer stands in -
    //it runs once when the runtime loads this assembly, before any test method. Mirrors Foreman.Core.Tests's
    //AssemblyInitialize: points ErrorLogging's process-wide default at a per-run temp directory so no test
    //in this assembly can reach the real errorlog.txt path, even one that reads LogFilePath without
    //wrapping it in UseIsolatedLogDirectory.
    internal static class UiTestAssemblySetup {
        internal static Action<ProductionGraph> ProductionAttachSolveContext { get; private set; } = null!;

        [ModuleInitializer]
        internal static void Initialize() {
            string directory = Path.Combine(Path.GetTempPath(), "foreman-uitests-errorlog-" + Guid.NewGuid().ToString("N"));
            ErrorLogging.SetDefaultLogDirectory(directory);

            string dbDirectory = Path.Combine(Path.GetTempPath(), "foreman-uitests-db-" + Guid.NewGuid().ToString("N"));
            PresetProcessor.SetDefaultUserDataDirectoryOverride(dbDirectory);

            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("en-US");

            App.DefaultAppearanceSource = () => new FixedAppearance();

            //Nothing in this assembly may reach the session bus: the portal reader is replaced for the whole run.
            ButtonLayout.UseCurrent(ButtonLayout.Fallback);

            ProductionAttachSolveContext = Foreman.App.Canvas.GraphViewer.AttachSolveContext;
            Foreman.App.Canvas.GraphViewer.AttachSolveContext = graph => ManualTaskScheduler.InstallInline(graph);
        }
    }
}
