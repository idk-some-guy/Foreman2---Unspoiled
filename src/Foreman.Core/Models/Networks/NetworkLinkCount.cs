using Foreman.Models.Nodes;

namespace Foreman.Models.Networks {
    public sealed record NetworkLinkCount(NodeLink Link, Network Network, double LoadsPerMinute, int? RobotsShare, double ShortPerSec);
}
