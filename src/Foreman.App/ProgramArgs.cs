using Foreman.Kit.Platform;
using System;
using System.Collections.Generic;

namespace Foreman.App {
    public sealed record ProgramArgs(bool Gallery, IReadOnlyList<string> Files) {
        public static ProgramArgs Parse(string[] args) {
            bool gallery = false;
            List<string> files = [];
            for (int i = 0; i < args.Length; i++) {
                if (args[i] == "--gallery")
                    gallery = true;
                else if (args[i] == "--chrome") {
                    if (i + 1 < args.Length && Chrome.IsOverrideName(args[i + 1]))
                        i++;
                }
                else if (!args[i].StartsWith("--chrome=", StringComparison.Ordinal))
                    files.Add(args[i]);
            }
            return new ProgramArgs(gallery, files);
        }
    }
}
