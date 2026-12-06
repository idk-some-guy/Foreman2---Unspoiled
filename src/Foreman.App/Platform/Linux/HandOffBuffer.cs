using System;
using System.Collections.Generic;

namespace Foreman.App.Platform.Linux {
    internal sealed class HandOffBuffer(Action<IReadOnlyList<string>> deliver) {
        private readonly object gate = new();
        private List<IReadOnlyList<string>>? pending = [];

        internal void Receive(IReadOnlyList<string> paths) {
            lock (gate) {
                if (pending is not null)
                    pending.Add(paths);
                else
                    deliver(paths);
            }
        }

        internal void MarkReady() {
            lock (gate) {
                if (pending is null)
                    return;
                List<IReadOnlyList<string>> queued = pending;
                pending = null;
                foreach (IReadOnlyList<string> paths in queued)
                    deliver(paths);
            }
        }
    }
}
