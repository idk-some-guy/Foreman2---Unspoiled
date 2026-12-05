using Foreman.Models.Nodes;
using System.Collections.Generic;

namespace Foreman.Models.Networks {
    public sealed record NetworkNodeCount(NetworkNode Node, IReadOnlyList<NetworkItemCount> Items, int Stations, bool IsShort);
}
