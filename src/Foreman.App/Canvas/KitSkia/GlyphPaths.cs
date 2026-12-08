using SkiaSharp;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Foreman.App.Canvas.KitSkia {
    public static class GlyphPaths {
        private static readonly Dictionary<string, string> Masters = new() {
            ["Kit.Glyph.Node.Over"] = "M10,16 V4.5 M5.5,9 L10,4.5 L14.5,9",
            ["Kit.Glyph.Node.Short"] = "M10,4 V15.5 M5.5,11 L10,15.5 L14.5,11",
            ["Kit.Glyph.Node.Error"] = "M10,4 V11.5 M10,15.6 V15.7",
            ["Kit.Glyph.Node.Key"] = "M2.8,10 A3.2,3.2 0 1,0 9.2,10 A3.2,3.2 0 1,0 2.8,10 Z M9.2,10 H17 M14,10 V13 M16.5,10 V12.5",
            ["Kit.Glyph.Canvas.Paused"] = "M7.5,5 V15 M12.5,5 V15",
            ["Kit.Glyph.Link.Orthogonal"] = "M3,15 H9 V5 H17 M7.2,10 A1.8,1.8 0 1,0 10.8,10 A1.8,1.8 0 1,0 7.2,10 Z",
            ["Kit.Glyph.Link.Rounded"] = "M3,15 C9,15 11,5 17,5",
            ["Kit.Glyph.Beacon"] = "M10,4 v3 M6,9 h8 M7,9 l-2,7 h10 l-2,-7",
            ["Kit.Glyph.Beacon.Fill"] = "M11.2,2.6 A1.2,1.2 0 1,0 8.8,2.6 A1.2,1.2 0 1,0 11.2,2.6 Z",
            ["Kit.Glyph.RadialSpoil"] = "M9.5,2 V11 M5,7 L9.5,11 L14,7 M4,14 Q7,12 9.5,14 Q12,16 15,14",
            ["Kit.Glyph.RadialPlant"] = "M9.5,17 V8 M9.5,10 Q5,9 4,4 M9.5,10 Q14,9 15,4",
            ["Kit.Glyph.Belt"] = "M6.5,5 H13.5 A5,5 0 0,1 13.5,15 H6.5 A5,5 0 0,1 6.5,5 Z M9.25,7.75 L11.75,10 L9.25,12.25",
            ["Kit.Glyph.Pump"] = "M2.5,10 H5.5 M14.5,10 H17.5 M5.5,10 A4.5,4.5 0 1,1 14.5,10 A4.5,4.5 0 1,1 5.5,10 Z M8.75,7.75 L12.25,10 L8.75,12.25 Z",
            ["Kit.Glyph.Train"] = "M5.5,3.5 H14.5 A2,2 0 0,1 16.5,5.5 V12.5 A2,2 0 0,1 14.5,14.5 H5.5 A2,2 0 0,1 3.5,12.5 V5.5 A2,2 0 0,1 5.5,3.5 Z M3.5,8.5 H16.5 M7,11.75 H7.01 M13,11.75 H13.01 M7,16.5 L5.25,18 M13,16.5 L14.75,18",
            ["Kit.Glyph.Bots"] = "M10,7.75 A2.25,2.25 0 1,1 10,12.25 A2.25,2.25 0 1,1 10,7.75 Z M8.4,8.4 L5.75,5.75 M11.6,8.4 L14.25,5.75 M8.4,11.6 L5.75,14.25 M11.6,11.6 L14.25,14.25 M2.75,4.5 A1.75,1.75 0 1,1 6.25,4.5 A1.75,1.75 0 1,1 2.75,4.5 Z M13.75,4.5 A1.75,1.75 0 1,1 17.25,4.5 A1.75,1.75 0 1,1 13.75,4.5 Z M2.75,15.5 A1.75,1.75 0 1,1 6.25,15.5 A1.75,1.75 0 1,1 2.75,15.5 Z M13.75,15.5 A1.75,1.75 0 1,1 17.25,15.5 A1.75,1.75 0 1,1 13.75,15.5 Z",
            ["Kit.Glyph.Inserter"] = "M3.5,16.5 H10.5 M7,16.5 V10.5 A5.5,5.5 0 0,1 12.5,5 H16.5 M14.25,2.75 L16.5,5 L14.25,7.25",
            ["Kit.Glyph.Rocket"] = "M10,2.5 C12.75,4.5 13.5,7.5 13.5,10.5 V14.5 H6.5 V10.5 C6.5,7.5 7.25,4.5 10,2.5 Z M6.5,11 L4,13.5 V16 L6.5,14.5 M13.5,11 L16,13.5 V16 L13.5,14.5 M10,7 A1.5,1.5 0 1,1 10,10 A1.5,1.5 0 1,1 10,7 Z M8.5,17 L10,18.5 L11.5,17",
            ["Kit.Glyph.Plus"] = "M9.1,4.4 H10.9 V9.1 H15.6 V10.9 H10.9 V15.6 H9.1 V10.9 H4.4 V9.1 H9.1 Z",
            ["Kit.Glyph.Share"] = "M3,5.5 H7.5 A3,3 0 0,1 10.5,8.5 V10 M3,14.5 H7.5 A3,3 0 0,0 10.5,11.5 V10 M10.5,10 H17 M14.5,7.5 L17,10 L14.5,12.5",
        };

        private static readonly Dictionary<string, string> BadgeMasters = new() {
            ["Kit.Glyph.Node.Over"] = "M5,8 V2.25 M2.75,4.5 L5,2.25 L7.25,4.5",
            ["Kit.Glyph.Node.Short"] = "M5,2 V7.75 M2.75,5.5 L5,7.75 L7.25,5.5",
            ["Kit.Glyph.Node.Error"] = "M5,2 V5.75 M5,7.8 V7.85",
            ["Kit.Glyph.Node.Key"] = "M1.4,5 A1.6,1.6 0 1,0 4.6,5 A1.6,1.6 0 1,0 1.4,5 Z M4.6,5 H8.5 M7,5 V6.5 M8.25,5 V6.25",
        };

        private static readonly ConcurrentDictionary<string, SKPath> Parsed = new();
        private static readonly ConcurrentDictionary<string, SKPath> ParsedBadges = new();

        //The returned path is shared; callers draw it and never mutate it.
        public static SKPath Get(string key) => Parsed.GetOrAdd(key, k => SKPath.ParseSvgPathData(Masters[k]));

        public static SKPath GetBadge(string key) => ParsedBadges.GetOrAdd(key, k => SKPath.ParseSvgPathData(BadgeMasters[k]));
    }
}
