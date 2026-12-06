using System;
using System.Collections.Generic;

namespace Foreman.App.Platform.Linux {
    internal sealed class HandOffBuffer(Action<IReadOnlyList<string>> deliver) {
        private readonly object gate = new();
        private List<IReadOnlyList<string>>? pending = [];

        internal void Receive(IReadOnlyList<string> paths) {
            lock (gate) {
                if (pending is not null) {
                    pending.Add(paths);
                    return;
                }
            }
            deliver(paths);
        }

        internal void MarkReady() {
            List<IReadOnlyList<string>> queued;
            lock (gate) {
                if (pending is null)
                    return;
                queued = pending;
                pending = null;
            }
            foreach (IReadOnlyList<string> paths in queued)
                deliver(paths);
        }
    }
}
