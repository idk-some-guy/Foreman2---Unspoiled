using Foreman;
using Foreman.DataCaching;
using Foreman.DataCaching.Storage;
using Foreman.Core.Tests.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;

namespace Foreman.Core.Tests {
    //Covers PresetImporter (io-reference.md §4, upstream PresetImportForm.ProcessPreset) - the
    //UI-independent pipeline: throwaway test save, the foremanexport mod run, marker-delimited output
    //parse, and the new preset's .pjson/.json/.dat write. Lives in Foreman.Core so it's driven against
    //StubFactorioHarness under plain MSTest, the same way SaveFileReader (§5) already is.
    [TestClass]
    [UnsupportedOSPlatform("windows")]
    public class PresetImporterTests {
        private static readonly Func<int, int, Task<bool>> AlwaysContinue = (_, _) => Task.FromResult(true);
        private static readonly Func<int, int, Task<bool>> NeverContinue = (_, _) => Task.FromResult(false);

        private static string NewTempDir() {
            string dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(dir);
            return dir;
        }

        //Builds a Contents-style install directory (installPath/MacOS/factorio, matching
        //FactorioPathsProcessor.GetExecutablePath) whose stub factorio script always touches temp-save.zip
        //in the caller's working directory (not next to itself) and emits the given marker sections - the
        //same script answers both the --create and the --benchmark call, since neither call site cares what
        //the OTHER call's output looked like.
        private static (string installPath, string modsPath, string scratchDir) BuildFixture(string lnSection, string p1Section, string p2Section) {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            StubFactorioHarness.WriteExportScript(macOsDir, lnSection, p1Section, p2Section);
            string installPath = Path.GetDirectoryName(macOsDir)!;
            Directory.CreateDirectory(Path.Combine(installPath, "data"));
            return (installPath, NewTempDir(), NewTempDir());
        }

        private static string MacOsDirOf(string installPath) => Path.Combine(installPath, "MacOS");

        //---- live name filter (reference §4 step 8) -------------------------------------------------------

        [TestMethod]
        public void FilterName_StripsEverythingButLettersDigitsAndAllowedPunctuation() {
            string filtered = PresetImporter.FilterName("Ab1 (2)-_.!@#$%^&*");

            Assert.AreEqual("Ab1 (2)-_.", filtered);
        }

        //---- happy path (reference §4 steps 1-8) ----------------------------------------------------------

        [TestMethod]
        public async Task ProcessPreset_HappyPath_WritesThreeFilesToUserDirectory_AndResolvesLidToLocalisedName() {
            const string p2 = "{\"mods\":[],\"items\":[{\"name\":\"iron-plate\",\"lid\":\"$0\"}]}";
            var (installPath, modsPath, scratchDir) = BuildFixture(
                "$0<#~#>Unknown key: \"Iron Plate\"", "{}", p2);
            string userPresetsDir = NewTempDir();
            var progressValues = new List<KeyValuePair<int, string>>();
            var progress = new Progress<KeyValuePair<int, string>>(progressValues.Add);

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "My Test Preset", userPresetsDir, progress, AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Ok, result.Outcome);
            Assert.AreEqual("My Test Preset", result.NewPresetName);

            string basePath = Path.Combine(userPresetsDir, "My Test Preset");
            Assert.IsTrue(File.Exists(basePath + ".pjson"));
            Assert.IsTrue(File.Exists(basePath + ".json"));
            Assert.IsTrue(File.Exists(basePath + ".dat"));
            Assert.IsTrue(File.ReadAllText(basePath + ".pjson").Contains("\"Iron Plate\"", StringComparison.Ordinal));
            Assert.IsFalse(File.ReadAllText(basePath + ".pjson").Contains("\"lid\"", StringComparison.Ordinal));

            //no leftover scratch state: temp-save.zip gone from the scratch dir, bundled mod folder removed.
            Assert.IsFalse(File.Exists(Path.Combine(scratchDir, "temp-save.zip")));
            Assert.IsFalse(Directory.Exists(Path.Combine(modsPath, "foremanexport_2.0.0")));

            //never touches the Factorio executable's own directory - the working-directory pin (io-reference.md
            //§4 step 1) keeps temp-save.zip out of there entirely.
            Assert.IsFalse(File.Exists(Path.Combine(MacOsDirOf(installPath), "temp-save.zip")));
        }

        [TestMethod]
        public async Task ProcessPreset_ResolvedIcon_RealBytesLandOnDiskAndInDb() {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            string installPath = Path.GetDirectoryName(macOsDir)!;
            string dataBaseDir = Path.Combine(installPath, "data", "base", "graphics");
            Directory.CreateDirectory(dataBaseDir);
            File.Copy(Path.Combine(AppPaths.ExecutableDirectory, "Graphics", "UnknownIcon.png"), Path.Combine(dataBaseDir, "icon.png"));
            const string p1 = "{\"items\":[{\"icon_name\":\"icon.i.iron-plate\",\"icon_data\":{\"icon\":\"__base__/graphics/icon.png\",\"icon_size\":32}}]}";
            const string p2 = "{\"mods\":[]}";
            StubFactorioHarness.WriteExportScript(macOsDir, "", p1, p2);
            string modsPath = NewTempDir();
            string scratchDir = NewTempDir();
            string userPresetsDir = NewTempDir();
            string userDataDir = NewTempDir();

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Icon Db Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None,
                userDataDirectoryOverride: userDataDir);

            Assert.AreEqual(PresetImportOutcome.Ok, result.Outcome, result.WarningMessage);

            string basePath = Path.Combine(userPresetsDir, "Icon Db Preset");
            Assert.IsTrue(File.Exists(basePath + ".dat"));
            List<ForemanIconCacheFile.FoicEntry> onDiskEntries = await ForemanIconCacheFile.ReadEntriesAsync(basePath + ".dat");
            Assert.AreEqual(1, onDiskEntries.Count);
            Assert.AreEqual("icon.i.iron-plate", onDiskEntries[0].Name);

            using ForemanDbContext db = ForemanDbContext.Open(StoragePaths.DbPath(userDataDir));
            List<string> dbIconNames = [.. IconStore.ReadPresetIcons(db, "Icon Db Preset").Select(icon => icon.Name)];
            Assert.AreEqual(1, dbIconNames.Count);
            Assert.AreEqual("icon.i.iron-plate", dbIconNames[0]);
        }

        // Red-first for the working-directory pin (io-reference.md §4 step 1): before FactorioBenchmarkRunner.Run
        // pinned ProcessStartInfo.WorkingDirectory to the caller-supplied scratch directory, the stub script
        // below would find no sentinel file (it isn't the process's real cwd), never touch temp-save.zip, and
        // the pipeline would fail with "did not create the test save" instead of succeeding.
        [TestMethod]
        public async Task ProcessPreset_RunsFactorioWithWorkingDirectoryPinnedToTheScratchDirectory() {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            string installPath = Path.GetDirectoryName(macOsDir)!;
            Directory.CreateDirectory(Path.Combine(installPath, "data"));
            string scratchDir = NewTempDir();
            File.WriteAllText(Path.Combine(scratchDir, "sentinel.txt"), "");
            string modsPath = NewTempDir();
            string userPresetsDir = NewTempDir();

            //Only touches temp-save.zip (and emits the marker output the pipeline needs) when the process's
            //own working directory is exactly scratchDir - proving the WorkingDirectory pin, not merely that
            //some writable cwd happened to be used.
            StubFactorioHarness.WriteScript(macOsDir,
                "test -f ./sentinel.txt && touch ./temp-save.zip\n" +
                "cat <<'FOREMAN_EOF'\n" +
                "<<<START-EXPORT-LN>>>\n\n<<<END-EXPORT-LN>>>\n" +
                "<<<START-EXPORT-P1>>>\n{}\n<<<END-EXPORT-P1>>>\n" +
                "<<<START-EXPORT-P2>>>\n{\"mods\":[]}\n<<<END-EXPORT-P2>>>\n" +
                "FOREMAN_EOF\n" +
                "exit 0\n");

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Cwd Pinned Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Ok, result.Outcome);
        }

        //(PresetResolver's own dual-directory read is covered where PresetResolver lives, in
        //Foreman.App.Tests - this pipeline only owns writing the three files into userPresetsDir.)

        private static string ExportOutput(string ln, string p1, string p2, bool endP2 = true) =>
            "<<<START-EXPORT-LN>>>\n" + ln + "\n<<<END-EXPORT-LN>>>\n" +
            "<<<START-EXPORT-P1>>>\n" + p1 + "\n<<<END-EXPORT-P1>>>\n" +
            "<<<START-EXPORT-P2>>>\n" + p2 + "\n" + (endP2 ? "<<<END-EXPORT-P2>>>\n" : "");

        [TestMethod]
        public async Task WritePresetFromExportOutput_ValidOutput_WritesThreeFiles() {
            string output = ExportOutput("$0<#~#>Unknown key: \"Iron Plate\"", "{}", "{\"mods\":[],\"items\":[{\"name\":\"iron-plate\",\"lid\":\"$0\"}]}");
            string basePath = Path.Combine(NewTempDir(), "Written Preset");

            PresetImporter.Result result = await PresetImporter.WritePresetFromExportOutput(
                output, NewTempDir(), NewTempDir(), NewTempDir(), basePath, new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Ok, result.Outcome);
            Assert.IsTrue(File.Exists(basePath + ".pjson"));
            Assert.IsTrue(File.Exists(basePath + ".json"));
            Assert.IsTrue(File.Exists(basePath + ".dat"));
            string text = File.ReadAllText(basePath + ".pjson");
            Assert.IsTrue(text.Contains("\"Iron Plate\"", StringComparison.Ordinal));
            Assert.IsFalse(text.Contains("\"lid\"", StringComparison.Ordinal));
        }

        [TestMethod]
        public async Task WritePresetFromExportOutput_MissingEndMarker_FailsAndWritesNothing() {
            string output = ExportOutput("", "{}", "{\"mods\":[]}", endP2: false);
            string presetsDir = NewTempDir();

            PresetImporter.Result result = await PresetImporter.WritePresetFromExportOutput(
                output, NewTempDir(), NewTempDir(), NewTempDir(), Path.Combine(presetsDir, "Broken Preset"), new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual(FactorioRunFailure.ExportIncomplete, result.Failure);
            Assert.AreEqual(0, Directory.GetFileSystemEntries(presetsDir).Length);
        }

        //---- failure branches: verbatim messages + zero-debris cleanup (reference §4 step 3, 8) -----------

        [TestMethod]
        public async Task ProcessPreset_AnotherInstanceRunningDuringCreate_ReturnsFailedWithVerbatimMessage_AndCleansUp() {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            StubFactorioHarness.WriteAnotherInstanceScript(macOsDir);
            string installPath = Path.GetDirectoryName(macOsDir)!;
            string modsPath = NewTempDir();
            string scratchDir = NewTempDir();
            string userPresetsDir = NewTempDir();

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Blocked Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual(
                "Foreman export could not be completed because this instance of Factorio is currently running. Please stop expanding the factory for just a brief moment and let the export commence in peace!",
                result.WarningMessage);
            Assert.AreEqual(FactorioRunFailure.AnotherInstanceRunning, result.Failure);
            AssertNoDebris(scratchDir, modsPath, userPresetsDir, "Blocked Preset");
        }

        [TestMethod]
        public async Task ProcessPreset_FactorioCrashesDuringCreate_ReturnsFailedWithVerbatimMessage_AndCleansUp() {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            StubFactorioHarness.WriteCrashScript(macOsDir);
            string installPath = Path.GetDirectoryName(macOsDir)!;
            string modsPath = NewTempDir();
            string scratchDir = NewTempDir();
            string userPresetsDir = NewTempDir();

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Crashed Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual(
                "Factorio crashed while creating the test save for preset export.\n\n" +
                "This is usually caused by a bug in one of your enabled mods, not by Foreman. " +
                "Open factorio-current.log in your Factorio user data folder for details, " +
                "then try disabling mods until Factorio can start a new game with the same mod list.",
                result.WarningMessage);
            Assert.AreEqual(FactorioRunFailure.Crashed, result.Failure);
            Assert.AreEqual(FactorioCrashPhase.CreatingTestSave, result.CrashPhase);
            AssertNoDebris(scratchDir, modsPath, userPresetsDir, "Crashed Preset");
        }

        [TestMethod]
        public async Task ProcessPreset_FactorioCrashesDuringTheExportScripts_IsACrashInThatPhase() {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            StubFactorioHarness.WriteScript(macOsDir,
                "case \"$*\" in\n" +
                "  *--create*) touch ./temp-save.zip; exit 0 ;;\n" +
                "  *) printf 'Received SIGSEGV\\n'; exit 1 ;;\n" +
                "esac\n");
            string installPath = Path.GetDirectoryName(macOsDir)!;
            string modsPath = NewTempDir();
            string scratchDir = NewTempDir();
            string userPresetsDir = NewTempDir();

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Export Crash Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual(FactorioRunFailure.Crashed, result.Failure);
            Assert.AreEqual(FactorioCrashPhase.RunningExportScripts, result.CrashPhase);
            AssertNoDebris(scratchDir, modsPath, userPresetsDir, "Export Crash Preset");
        }

        [TestMethod]
        public async Task ProcessPreset_ExecutableMissing_IsAnInvalidInstall() {
            string installPath = NewTempDir();

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), NewTempDir(), NewTempDir(), "No Exe Preset", NewTempDir(),
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual(FactorioRunFailure.InvalidInstall, result.Failure);
            Assert.AreEqual(FactorioInstallProblem.ExecutableMissing, result.InstallCheck?.Problem);
        }

        [TestMethod]
        public async Task ProcessPreset_ModsFolderUnderAReadOnlyParent_IsModsFolderNoAccess() {
            var (installPath, _, scratchDir) = BuildFixture("", "{}", "{\"mods\":[]}");
            string readOnlyParent = NewTempDir();
            File.SetUnixFileMode(readOnlyParent, UnixFileMode.UserRead | UnixFileMode.UserExecute);

            try {
                PresetImporter.Result result = await PresetImporter.ProcessPreset(
                    installPath, new FactorioGameVersion(2, 0, 76), Path.Combine(readOnlyParent, "mods"), scratchDir, "No Access Preset", NewTempDir(),
                    new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

                Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
                Assert.AreEqual(FactorioRunFailure.ModsFolderNoAccess, result.Failure);
            } finally {
                File.SetUnixFileMode(readOnlyParent, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        [TestMethod]
        public async Task ProcessPreset_ModsPathIsAFile_IsModsFolderUnreadable() {
            var (installPath, _, scratchDir) = BuildFixture("", "{}", "{\"mods\":[]}");
            string modsFile = Path.Combine(NewTempDir(), "mods");
            File.WriteAllText(modsFile, "not a folder");

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsFile, scratchDir, "File Mods Preset", NewTempDir(),
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual(FactorioRunFailure.ModsFolderUnreadable, result.Failure);
        }

        [TestMethod]
        public async Task ProcessPreset_AFileSquatsTheExportModsFolderName_IsHelperModCopyFailed() {
            var (installPath, modsPath, scratchDir) = BuildFixture("", "{}", "{\"mods\":[]}");
            File.WriteAllText(Path.Combine(modsPath, "foremanexport_2.0.0"), "not a folder");

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Squatted Preset", NewTempDir(),
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual(FactorioRunFailure.HelperModCopyFailed, result.Failure);
        }

        [TestMethod]
        public async Task ProcessPreset_TempSaveMissingAfterCreate_ReturnsFailedWithVerbatimMessage() {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            StubFactorioHarness.WriteEchoScript(macOsDir, "did nothing useful\n"); //never touches temp-save.zip
            string installPath = Path.GetDirectoryName(macOsDir)!;
            string modsPath = NewTempDir();
            string scratchDir = NewTempDir();
            string userPresetsDir = NewTempDir();

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "No Save Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual(
                "Factorio did not create the test save (temp-save.zip) needed for preset export.\n\n" +
                "Factorio may have crashed or exited early. Check factorio-current.log in your Factorio user data folder " +
                "and try disabling mods until you can create a new game with the same mod list.",
                result.WarningMessage);
            Assert.AreEqual(FactorioRunFailure.TestSaveNotCreated, result.Failure);
            AssertNoDebris(scratchDir, modsPath, userPresetsDir, "No Save Preset");
        }

        [TestMethod]
        public async Task ProcessPreset_ExportMissingMarkers_ReturnsTheModConflictMessage() {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            StubFactorioHarness.WriteScript(macOsDir, "touch ./temp-save.zip\nprintf 'nothing useful here\\n'\nexit 0\n");
            string installPath = Path.GetDirectoryName(macOsDir)!;
            string modsPath = NewTempDir();
            string scratchDir = NewTempDir();
            string userPresetsDir = NewTempDir();

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Conflict Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual(
                "Foreman export could not be completed - possible mod conflict detected. Please run Factorio and ensure it can successfully load to menu before retrying.",
                result.WarningMessage);
            Assert.AreEqual(FactorioRunFailure.ExportIncomplete, result.Failure);
            AssertNoDebris(scratchDir, modsPath, userPresetsDir, "Conflict Preset");
        }

        [TestMethod]
        public async Task ProcessPreset_ExportMissingMarkers_TempSaveDoesNotExistVariant_ReturnsTheSaveSpecificMessage() {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            StubFactorioHarness.WriteScript(macOsDir, "touch ./temp-save.zip\nprintf 'temp-save.zip does not exist\\n'\nexit 0\n");
            string installPath = Path.GetDirectoryName(macOsDir)!;
            string modsPath = NewTempDir();
            string scratchDir = NewTempDir();
            string userPresetsDir = NewTempDir();

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Save Missing Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual(
                "Foreman export could not finish because Factorio could not load the test save (temp-save.zip). " +
                "The save may not have been created in the previous step; check factorio-current.log for crashes or errors.",
                result.WarningMessage);
            Assert.AreEqual(FactorioRunFailure.TestSaveNotLoaded, result.Failure);
        }

        [TestMethod]
        public async Task ProcessPreset_JsonParsingFails_ReturnsVerbatimMessage_AndWritesDebugDumps() {
            var (installPath, modsPath, scratchDir) = BuildFixture("", "not valid json {{{", "{\"mods\":[]}");
            string userPresetsDir = NewTempDir();

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Bad Json Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual("Foreman export could not be completed - unknown json parsing error.\nSorry", result.WarningMessage);
            Assert.AreEqual(FactorioRunFailure.ExportUnreadable, result.Failure);
            //Debug dumps land in Foreman's own scratch directory (matching upstream's Application.StartupPath,
            //Foreman's own directory - not Factorio's), never in the Factorio bundle itself.
            Assert.IsTrue(File.Exists(Path.Combine(scratchDir, "_iconJObjectOut.json")));
            Assert.IsTrue(File.Exists(Path.Combine(scratchDir, "_dataJObjectOut.json")));
            Assert.IsFalse(File.Exists(Path.Combine(MacOsDirOf(installPath), "_iconJObjectOut.json")));
            Assert.IsFalse(File.Exists(Path.Combine(MacOsDirOf(installPath), "_dataJObjectOut.json")));
        }

        private static Dictionary<string, byte[]> SeedPreset(string userPresetsDir, string name) {
            var seeded = new Dictionary<string, byte[]>();
            foreach (string extension in new[] { ".pjson", ".json", ".dat" }) {
                byte[] bytes = System.Text.Encoding.UTF8.GetBytes("original" + extension);
                File.WriteAllBytes(Path.Combine(userPresetsDir, name + extension), bytes);
                seeded[extension] = bytes;
            }
            return seeded;
        }

        private static void AssertSeededPresetUntouched(string userPresetsDir, string name, Dictionary<string, byte[]> seeded) {
            foreach ((string extension, byte[] bytes) in seeded)
                CollectionAssert.AreEqual(bytes, File.ReadAllBytes(Path.Combine(userPresetsDir, name + extension)));
        }

        [TestMethod]
        public async Task ProcessPreset_ExportMissingMarkers_LeavesAnExistingSameNamedPresetUntouched() {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            StubFactorioHarness.WriteScript(macOsDir, "touch ./temp-save.zip\nprintf 'nothing useful here\\n'\nexit 0\n");
            string installPath = Path.GetDirectoryName(macOsDir)!;
            string userPresetsDir = NewTempDir();
            var seeded = SeedPreset(userPresetsDir, "Existing Preset");

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), NewTempDir(), NewTempDir(), "Existing Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual(FactorioRunFailure.ExportIncomplete, result.Failure);
            AssertSeededPresetUntouched(userPresetsDir, "Existing Preset", seeded);
        }

        [TestMethod]
        public async Task ProcessPreset_JsonParsingFails_LeavesAnExistingSameNamedPresetUntouched() {
            var (installPath, modsPath, scratchDir) = BuildFixture("", "not valid json {{{", "{\"mods\":[]}");
            string userPresetsDir = NewTempDir();
            var seeded = SeedPreset(userPresetsDir, "Existing Preset");

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Existing Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual(FactorioRunFailure.ExportUnreadable, result.Failure);
            AssertSeededPresetUntouched(userPresetsDir, "Existing Preset", seeded);
        }

        [TestMethod]
        public async Task ProcessPreset_ModMismatchAfterExport_LeavesAnExistingSameNamedPresetUntouched() {
            var (installPath, modsPath, scratchDir) = BuildFixture("", "{}", "{\"mods\":[{\"name\":\"ghost-mod\",\"version\":\"1.0.0\"}]}");
            string userPresetsDir = NewTempDir();
            var seeded = SeedPreset(userPresetsDir, "Existing Preset");

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Existing Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual(FactorioRunFailure.ModInconsistency, result.Failure);
            AssertSeededPresetUntouched(userPresetsDir, "Existing Preset", seeded);
        }

        [TestMethod]
        public async Task ProcessPreset_MissingIconsDeclined_LeavesAnExistingSameNamedPresetUntouched() {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            string installPath = Path.GetDirectoryName(macOsDir)!;
            Directory.CreateDirectory(Path.Combine(installPath, "data", "base", "graphics"));
            const string p1 = "{\"items\":[{\"icon_name\":\"icon.i.iron-plate\",\"icon_data\":{\"icon\":\"__base__/graphics/missing.png\",\"icon_size\":32}}]}";
            StubFactorioHarness.WriteExportScript(macOsDir, "", p1, "{\"mods\":[]}");
            string userPresetsDir = NewTempDir();
            var seeded = SeedPreset(userPresetsDir, "Existing Preset");

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), NewTempDir(), NewTempDir(), "Existing Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), NeverContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Cancel, result.Outcome);
            AssertSeededPresetUntouched(userPresetsDir, "Existing Preset", seeded);
            CollectionAssert.AreEquivalent(new[] { "Existing Preset.dat", "Existing Preset.json", "Existing Preset.pjson" },
                Directory.GetFiles(userPresetsDir).Select(Path.GetFileName).ToArray());
        }

        [TestMethod]
        public async Task ProcessPreset_CancelledMidImport_LeavesAnExistingSameNamedPresetUntouched() {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            string installPath = Path.GetDirectoryName(macOsDir)!;
            Directory.CreateDirectory(Path.Combine(installPath, "data", "base", "graphics"));
            const string p1 = "{\"items\":[{\"icon_name\":\"icon.i.iron-plate\",\"icon_data\":{\"icon\":\"__base__/graphics/missing.png\",\"icon_size\":32}}]}";
            StubFactorioHarness.WriteExportScript(macOsDir, "", p1, "{\"mods\":[]}");
            string userPresetsDir = NewTempDir();
            var seeded = SeedPreset(userPresetsDir, "Existing Preset");
            using var cts = new CancellationTokenSource();

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), NewTempDir(), NewTempDir(), "Existing Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), (_, _) => { cts.Cancel(); return Task.FromResult(false); }, cts.Token);

            Assert.AreEqual(PresetImportOutcome.Cancel, result.Outcome);
            AssertSeededPresetUntouched(userPresetsDir, "Existing Preset", seeded);
        }

        [TestMethod]
        public async Task ProcessPreset_SucceedingOverAnExistingPreset_ReplacesAllThreeFiles_AndLeavesNoStaging() {
            const string p2 = "{\"mods\":[],\"items\":[{\"name\":\"iron-plate\"}]}";
            var (installPath, modsPath, scratchDir) = BuildFixture("", "{}", p2);
            string userPresetsDir = NewTempDir();
            var seeded = SeedPreset(userPresetsDir, "Existing Preset");

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Existing Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Ok, result.Outcome);
            Assert.IsTrue(File.ReadAllText(Path.Combine(userPresetsDir, "Existing Preset.pjson")).Contains("iron-plate", StringComparison.Ordinal));
            foreach ((string extension, byte[] bytes) in seeded)
                CollectionAssert.AreNotEqual(bytes, File.ReadAllBytes(Path.Combine(userPresetsDir, "Existing Preset" + extension)), extension);
            CollectionAssert.AreEquivalent(new[] { "Existing Preset.dat", "Existing Preset.json", "Existing Preset.pjson" },
                Directory.GetFiles(userPresetsDir).Select(Path.GetFileName).ToArray());
            Assert.IsEmpty(Directory.GetFiles(scratchDir, "Existing Preset.*", SearchOption.AllDirectories));
        }

        [TestMethod]
        public async Task ProcessPreset_SwapFailsAfterTheFirstMove_RestoresTheOriginalsByteForByte() {
            var (installPath, modsPath, scratchDir) = BuildFixture("", "{}", "{\"mods\":[]}");
            string userPresetsDir = NewTempDir();
            var seeded = SeedPreset(userPresetsDir, "Existing Preset");
            int moves = 0;
            PresetImporter.SwapMoveHook = _ => { if (++moves == 2) throw new IOException("disk gone"); };

            try {
                await Assert.ThrowsExactlyAsync<IOException>(() => PresetImporter.ProcessPreset(
                    installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Existing Preset", userPresetsDir,
                    new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None));
            } finally {
                PresetImporter.SwapMoveHook = null;
            }

            AssertSeededPresetUntouched(userPresetsDir, "Existing Preset", seeded);
            CollectionAssert.AreEquivalent(new[] { "Existing Preset.dat", "Existing Preset.json", "Existing Preset.pjson" },
                Directory.GetFiles(userPresetsDir).Select(Path.GetFileName).ToArray());
        }

        //---- debris location: errorExporting.json + debug dumps land in scratch, never the Factorio bundle ----

        [TestMethod]
        public async Task ProcessPreset_TempSaveMissingAfterCreate_WritesErrorExportingJsonToScratchDirectory_NotExeDirectory() {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            StubFactorioHarness.WriteEchoScript(macOsDir, "did nothing useful\n");
            string installPath = Path.GetDirectoryName(macOsDir)!;
            string modsPath = NewTempDir();
            string scratchDir = NewTempDir();
            string userPresetsDir = NewTempDir();

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Debris Location Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.IsTrue(File.Exists(Path.Combine(scratchDir, "errorExporting.json")));
            Assert.IsFalse(File.Exists(Path.Combine(MacOsDirOf(installPath), "errorExporting.json")));
        }

        //A scratch directory the process can't write into (simulating a failed log write) must not swallow or
        //replace the original TempSaveMissing failure message - a failure log is never allowed to mask the
        //failure it was trying to record.
        [TestMethod]
        public async Task ProcessPreset_ScratchDirectoryUnwritable_ErrorExportingJsonWriteFailureDoesNotMaskOriginalMessage() {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            StubFactorioHarness.WriteEchoScript(macOsDir, "did nothing useful\n");
            string installPath = Path.GetDirectoryName(macOsDir)!;
            string modsPath = NewTempDir();
            string scratchDir = NewTempDir();
            string userPresetsDir = NewTempDir();
            File.SetUnixFileMode(scratchDir, UnixFileMode.UserRead | UnixFileMode.UserExecute);

            try {
                PresetImporter.Result result = await PresetImporter.ProcessPreset(
                    installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Unwritable Scratch Preset", userPresetsDir,
                    new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

                Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
                Assert.AreEqual(
                    "Factorio did not create the test save (temp-save.zip) needed for preset export.\n\n" +
                    "Factorio may have crashed or exited early. Check factorio-current.log in your Factorio user data folder " +
                    "and try disabling mods until you can create a new game with the same mod list.",
                    result.WarningMessage);
            } finally {
                File.SetUnixFileMode(scratchDir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        [TestMethod]
        public async Task ProcessPreset_ModInconsistency_ReturnsVerbatimMessage_AndCleansUp() {
            //a mod with no matching folder/zip in modsPath, and not one of the always-available core mods.
            const string p2 = "{\"mods\":[{\"name\":\"some-unmapped-mod\",\"version\":\"1.0.0\"}]}";
            var (installPath, modsPath, scratchDir) = BuildFixture("", "{}", p2);
            string userPresetsDir = NewTempDir();

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Inconsistent Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual("Mod inconsistency detected. Try to see if launching Factorio gives an error?", result.WarningMessage);
            Assert.AreEqual(FactorioRunFailure.ModInconsistency, result.Failure);
            AssertNoDebris(scratchDir, modsPath, userPresetsDir, "Inconsistent Preset");
        }

        //---- icon partial-failure interactive gate (reference §4 step 6) ----------------------------------

        private const string IconWithOneUnresolvablePath =
            "{\"items\":[{\"icon_name\":\"widget\",\"icon_data\":{\"icon\":\"__base__/missing.png\",\"icon_size\":32}}]}";

        [TestMethod]
        public async Task ProcessPreset_IconsPartiallyMissing_UserDeclines_ReturnsCancel_AndRemovesThePartialPreset() {
            var (installPath, modsPath, scratchDir) = BuildFixture("", IconWithOneUnresolvablePath, "{\"mods\":[]}");
            string userPresetsDir = NewTempDir();

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Declined Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), NeverContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Cancel, result.Outcome);
            AssertNoDebris(scratchDir, modsPath, userPresetsDir, "Declined Preset");
        }

        [TestMethod]
        public async Task ProcessPreset_IconsPartiallyMissing_UserConfirms_ReturnsOk_KeepsTheWrittenFiles() {
            var (installPath, modsPath, scratchDir) = BuildFixture("", IconWithOneUnresolvablePath, "{\"mods\":[]}");
            string userPresetsDir = NewTempDir();
            (int failed, int total) captured = default;
            Func<int, int, Task<bool>> confirm = (f, t) => { captured = (f, t); return Task.FromResult(true); };

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Confirmed Preset", userPresetsDir,
                new Progress<KeyValuePair<int, string>>(), confirm, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Ok, result.Outcome);
            Assert.AreEqual((1, 1), captured);
            string basePath = Path.Combine(userPresetsDir, "Confirmed Preset");
            Assert.IsTrue(File.Exists(basePath + ".pjson"));
            Assert.IsTrue(File.Exists(basePath + ".dat"));
        }

        [TestMethod]
        public async Task ProcessPreset_DbImportFails_StillReturnsOk_FilesRemainOnDisk() {
            const string p2 = "{\"mods\":[]}";
            var (installPath, modsPath, scratchDir) = BuildFixture("", "{}", p2);
            string userPresetsDir = NewTempDir();
            string userDataDir = NewTempDir();

            using (ForemanDbContext db = ForemanDbContext.Open(StoragePaths.DbPath(userDataDir)))
                _ = db.SchemaVersions.Count();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.SetUnixFileMode(userDataDir, UnixFileMode.UserRead | UnixFileMode.UserExecute);

            try {
                PresetImporter.Result result = await PresetImporter.ProcessPreset(
                    installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Db Fail Preset", userPresetsDir,
                    new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None,
                    userDataDirectoryOverride: userDataDir);

                Assert.AreEqual(PresetImportOutcome.Ok, result.Outcome, result.WarningMessage);
                string basePath = Path.Combine(userPresetsDir, "Db Fail Preset");
                Assert.IsTrue(File.Exists(basePath + ".pjson"));
                Assert.IsTrue(File.Exists(basePath + ".json"));
                Assert.IsTrue(File.Exists(basePath + ".dat"));
            } finally {
                File.SetUnixFileMode(userDataDir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }

        //---- CleanupFailedImport in isolation (reference §4 step 8) ----------------------------------------

        [TestMethod]
        public void CleanupFailedImport_RemovesTempSaveModFolderAndPartialPresetFiles() {
            string macOsDir = StubFactorioHarness.CreateExecutableDirectory();
            string tempSavePath = Path.Combine(macOsDir, "temp-save.zip");
            File.WriteAllText(tempSavePath, "stand-in");
            string modsPath = NewTempDir();
            Directory.CreateDirectory(Path.Combine(modsPath, "foremanexport_2.0.0"));
            File.WriteAllText(Path.Combine(modsPath, "mod-list.json"), "{\"mods\":[{\"name\":\"foremanexport\",\"enabled\":true}]}");
            string presetBasePath = Path.Combine(NewTempDir(), "Half Written Preset");
            File.WriteAllText(presetBasePath + ".pjson", "{}");
            File.WriteAllText(presetBasePath + ".json", "{}");
            File.WriteAllText(presetBasePath + ".dat", "");

            PresetImporter.CleanupFailedImport(tempSavePath, modsPath, presetBasePath);

            Assert.IsFalse(File.Exists(tempSavePath));
            Assert.IsFalse(Directory.Exists(Path.Combine(modsPath, "foremanexport_2.0.0")));
            Assert.IsFalse(File.Exists(presetBasePath + ".pjson"));
            Assert.IsFalse(File.Exists(presetBasePath + ".json"));
            Assert.IsFalse(File.Exists(presetBasePath + ".dat"));
        }

        [TestMethod]
        public async Task ProcessPreset_LeftoverExportModOfOtherVersion_IsRemovedBeforeRun() {
            var (installPath, modsPath, scratchDir) = BuildFixture("", "{}", "{\"mods\":[]}");
            string stubPath = Path.Combine(MacOsDirOf(installPath), "factorio");
            File.WriteAllText(stubPath, File.ReadAllText(stubPath).Replace("#!/bin/sh\n", "#!/bin/sh\nls \"$2\" >> ./seen.txt\n", StringComparison.Ordinal));
            string nested = Path.Combine(modsPath, "foremanexport_2.1.0", "nested");
            Directory.CreateDirectory(nested);
            File.WriteAllText(Path.Combine(modsPath, "foremanexport_2.1.0", "info.json"), "{}");
            File.WriteAllText(Path.Combine(nested, "control.lua"), "stale");

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 0, 76), modsPath, scratchDir, "Leftover Preset", NewTempDir(),
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Ok, result.Outcome, result.WarningMessage);
            Assert.IsFalse(Directory.Exists(Path.Combine(modsPath, "foremanexport_2.1.0")));
            Assert.IsFalse(Directory.Exists(Path.Combine(modsPath, "foremanexport_2.0.0")));
            string seen = File.ReadAllText(Path.Combine(scratchDir, "seen.txt"));
            Assert.Contains("foremanexport_2.0.0", seen);
            Assert.DoesNotContain("foremanexport_2.1.0", seen);
        }

        [TestMethod]
        public async Task ProcessPreset_TwoOneInstall_CopiesTwoOneExportMod() {
            var (installPath, modsPath, scratchDir) = BuildFixture("", "{}", "{\"mods\":[]}");
            string stubPath = Path.Combine(MacOsDirOf(installPath), "factorio");
            File.WriteAllText(stubPath, File.ReadAllText(stubPath).Replace("#!/bin/sh\n", "#!/bin/sh\nls \"$2\" >> ./seen.txt\n", StringComparison.Ordinal));

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(2, 1, 24), modsPath, scratchDir, "Two One Preset", NewTempDir(),
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Ok, result.Outcome, result.WarningMessage);
            string seen = File.ReadAllText(Path.Combine(scratchDir, "seen.txt"));
            Assert.Contains("foremanexport_2.1.0", seen);
            Assert.DoesNotContain("foremanexport_2.0.0", seen);
        }

        [TestMethod]
        public async Task ProcessPreset_UnsupportedVersion_FailsWithoutTouchingModsFolder() {
            var (installPath, modsPath, scratchDir) = BuildFixture("", "{}", "{\"mods\":[]}");
            Directory.CreateDirectory(Path.Combine(modsPath, "foremanexport_2.1.0"));
            File.WriteAllText(Path.Combine(modsPath, "mod-list.json"), "{\"mods\":[{\"name\":\"foremanexport\",\"enabled\":true}]}");
            string[] before = [.. Directory.GetFileSystemEntries(modsPath, "*", SearchOption.AllDirectories).Order()];
            string modListBefore = File.ReadAllText(Path.Combine(modsPath, "mod-list.json"));

            PresetImporter.Result result = await PresetImporter.ProcessPreset(
                installPath, new FactorioGameVersion(3, 0, 0), modsPath, scratchDir, "Unsupported Preset", NewTempDir(),
                new Progress<KeyValuePair<int, string>>(), AlwaysContinue, CancellationToken.None);

            Assert.AreEqual(PresetImportOutcome.Failed, result.Outcome);
            Assert.AreEqual(FactorioRunFailure.InvalidInstall, result.Failure);
            Assert.AreEqual(FactorioInstallProblem.TooNew, result.InstallCheck?.Problem);
            CollectionAssert.AreEqual(before, Directory.GetFileSystemEntries(modsPath, "*", SearchOption.AllDirectories).Order().ToArray());
            Assert.AreEqual(modListBefore, File.ReadAllText(Path.Combine(modsPath, "mod-list.json")));
        }

        [TestMethod]
        public void CleanupFailedImport_LeftoverExportModOfAnyVersion_IsRemoved() {
            string modsPath = NewTempDir();
            foreach (string folder in new[] { "foremanexport_2.0.0", "foremanexport_2.1.0" }) {
                Directory.CreateDirectory(Path.Combine(modsPath, folder, "nested"));
                File.WriteAllText(Path.Combine(modsPath, folder, "nested", "control.lua"), "stale");
            }
            Directory.CreateDirectory(Path.Combine(modsPath, "other-mod_1.0.0"));

            PresetImporter.CleanupFailedImport(Path.Combine(NewTempDir(), "temp-save.zip"), modsPath);

            Assert.IsFalse(Directory.Exists(Path.Combine(modsPath, "foremanexport_2.0.0")));
            Assert.IsFalse(Directory.Exists(Path.Combine(modsPath, "foremanexport_2.1.0")));
            Assert.IsTrue(Directory.Exists(Path.Combine(modsPath, "other-mod_1.0.0")));
        }

        private static void AssertNoDebris(string scratchDir, string modsPath, string userPresetsDir, string presetName) {
            Assert.IsFalse(File.Exists(Path.Combine(scratchDir, "temp-save.zip")));
            Assert.IsFalse(Directory.Exists(Path.Combine(modsPath, "foremanexport_2.0.0")));
            Assert.IsFalse(File.Exists(Path.Combine(userPresetsDir, presetName + ".pjson")));
            Assert.IsFalse(File.Exists(Path.Combine(userPresetsDir, presetName + ".json")));
            Assert.IsFalse(File.Exists(Path.Combine(userPresetsDir, presetName + ".dat")));
        }
    }
}
