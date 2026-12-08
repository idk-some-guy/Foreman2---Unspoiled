namespace Foreman.Kit.Platform {
    public static class AccessKeys {
        public static string Label(string label) => Label(label, Chrome.Current);

        public static string Label(string label, UiChrome chrome) => chrome.UsesAccessKeys() ? label : label.Replace("_", "");

        public static string Escape(string text) => Chrome.Current.UsesAccessKeys() ? text.Replace("_", "__") : text;
    }
}
