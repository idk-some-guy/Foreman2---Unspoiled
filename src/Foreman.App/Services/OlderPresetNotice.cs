using Foreman.Kit.Platform;

namespace Foreman.App.Services {
    public static class OlderPresetNotice {
        public static string For(string? preset, string counted) {
            UiChrome chrome = Chrome.Current;
            string remedy = chrome == UiChrome.Mac ? "Update it" : "Import it again";
            return $"“{preset}” was made by an older version of Foreman. {remedy} from Factorio in {chrome.SettingsWord()} > Presets to count {counted}.";
        }
    }
}
