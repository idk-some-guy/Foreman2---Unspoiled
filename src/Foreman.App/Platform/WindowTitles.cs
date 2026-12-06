using Foreman.Kit.Platform;

namespace Foreman.App.Platform {
    public static class WindowTitles {
        private const string Product = "Foreman 2";

        public static string Main(string graph, bool dirty, UiChrome chrome) => chrome switch {
            UiChrome.Mac => dirty ? graph + " — Edited" : graph,
            UiChrome.Kde when dirty => $"{graph} [modified] — {Product}",
            _ => $"{graph} — {Product}",
        };

        public static string Research(string graph, UiChrome chrome) =>
            chrome == UiChrome.Mac ? "Research" : $"Research — {Dialogs.MiddleTruncate(graph)} — {Product}";

        public static string Fixed(string name, UiChrome chrome) =>
            chrome == UiChrome.Mac || name.EndsWith(Product, System.StringComparison.Ordinal) ? name : $"{name} — {Product}";
    }
}
