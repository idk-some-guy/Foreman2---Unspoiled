using Foreman.Kit.Platform;
using Avalonia.Platform;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.IO;

namespace Foreman.App.Canvas.Elements {
    //Divergence: upstream builds a GDI Font straight from the settings-provided family name (default
    //"Segoe UI"), a Windows-only font absent on macOS. This maps known Windows family names to a
    //macOS-available fallback stack, checked against SKFontManager's installed families, and falls back
    //further to the system default typeface when neither the requested family nor its mapped stack is
    //installed - mirroring upstream's try/catch-to-default without needing a font that doesn't exist here.
    internal static class AnnotationFontResolver {
        private static readonly Dictionary<string, string[]> FallbackStacks = new(StringComparer.OrdinalIgnoreCase) {
            ["Segoe UI"] = ["Helvetica Neue", "Arial"]
        };

        private static readonly Dictionary<string, string> LinuxGenerics = new(StringComparer.OrdinalIgnoreCase) {
            ["Segoe UI"] = "sans-serif",
            ["Helvetica Neue"] = "sans-serif",
            ["Sans Serif"] = "sans-serif",
            ["Times New Roman"] = "serif",
            ["Serif"] = "serif",
            ["Courier New"] = "monospace",
            ["Monospace"] = "monospace",
        };

        internal static string FamilyFor(string requestedFamily) =>
            !Chrome.HostIsMac && LinuxGenerics.TryGetValue(requestedFamily, out string? generic) ? generic : requestedFamily;

        private static readonly Lazy<SKData> InterRegular = new(() => LoadInter("Regular"));
        private static readonly Lazy<SKData> InterBold = new(() => LoadInter("Bold"));

        private static SKData LoadInter(string weight) {
            using Stream stream = AssetLoader.Open(new Uri($"avares://Avalonia.Fonts.Inter/Assets/Inter-{weight}.ttf"));
            return SKData.Create(stream);
        }

        public static SKTypeface Resolve(string requestedFamily, SKFontStyle style) {
            if (!Chrome.HostIsMac && requestedFamily.Equals("Inter", StringComparison.OrdinalIgnoreCase))
                return SKTypeface.FromData(style.Weight >= (int)SKFontStyleWeight.SemiBold ? InterBold.Value : InterRegular.Value);
            string mapped = FamilyFor(requestedFamily);
            if (mapped != requestedFamily)
                return SKTypeface.FromFamilyName(mapped, style) ?? SKTypeface.FromFamilyName(null, style);

            if (IsFamilyAvailable(requestedFamily))
                return SKFontManager.Default.MatchFamily(requestedFamily, style);

            if (FallbackStacks.TryGetValue(requestedFamily, out string[]? fallbacks))
                foreach (string fallback in fallbacks)
                    if (IsFamilyAvailable(fallback))
                        return SKFontManager.Default.MatchFamily(fallback, style);

            return SKTypeface.FromFamilyName(null, style);
        }

        private static bool IsFamilyAvailable(string family) {
            foreach (string candidate in SKFontManager.Default.FontFamilies)
                if (string.Equals(candidate, family, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }
    }
}
