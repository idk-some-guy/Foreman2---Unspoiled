using Foreman.DataCaching;
using System.IO;
using System.Threading.Tasks;

namespace Foreman.Core.Tests.support {
    /// <summary>Loads the Space Age preset once per test run (expensive).</summary>
    internal static class SpaceAgeDataCacheFixture {
        public const string PresetName = "Factorio 2.0 Space Age";

        public static string PresetsDirectory => PresetDataCacheFixture.PresetsDirectory;

        public static bool PresetsAvailable => Directory.Exists(PresetsDirectory);

        public static Task<DataCache> GetLoadedAsync(bool filterRecipes = true) =>
            PresetDataCacheFixture.GetLoadedAsync(PresetName, filterRecipes);

        public static void Reset() => PresetDataCacheFixture.Reset(PresetName);
    }
}
