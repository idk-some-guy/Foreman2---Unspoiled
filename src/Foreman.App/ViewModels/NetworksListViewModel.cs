using CommunityToolkit.Mvvm.ComponentModel;
using Foreman.Graph;
using Foreman.App.Views.Networks;
using Foreman.Models;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.App.ViewModels {
    public sealed record NetworkRow(Network Network, string Name, bool IsTrain, string Trailing, string Spoken);

    public sealed class NetworksListViewModel : ObservableObject, IDisposable {
        private readonly IProductionGraphSession session;
        private bool disposed;

        public NetworksListViewModel(IProductionGraphSession session) {
            this.session = session;
            session.Graph.NetworksChanged += OnGraphChanged;
            session.Graph.LogisticsUpdated += OnGraphChanged;
            session.GraphCleared += OnGraphChanged;
            Refresh();
        }

        public IReadOnlyList<NetworkRow> Rows { get; private set; } = [];
        public bool IsEmpty => Rows.Count == 0;
        public event EventHandler? Refreshed;

        private ProductionGraph Graph => session.Graph;

        public const string EmptyHeadline = "No networks";
        public const string EmptySentence = "Add a train or bot node with Add…, or press + for an empty network.";

        public Network AddNetwork(NetworkKind kind) => session.Editor.CreateNetwork(kind);

        public string? Rename(Network network, string text) {
            string trimmed = text.Trim();
            if (trimmed.Length == 0 || trimmed == network.Name)
                return null;
            return session.Editor.RenameNetwork(network.Id, trimmed)
                ? null
                : $"Another {(network.Kind == NetworkKind.Train ? "train" : "bot")} network is called {trimmed}.";
        }

        public (int Nodes, int Links) Contents(Network network) {
            List<NetworkNode> members = [.. Graph.MembersOf(network)];
            int links = members.SelectMany(m => m.InputLinks.Concat(m.OutputLinks)).Distinct().Count();
            return (members.Count, links);
        }

        public void Delete(Network network) => session.Editor.DeleteNetwork(network.Id);

        public IReadOnlyList<NodeId> MemberIds(Network network) {
            List<NodeId> ids = [];
            foreach (NetworkNode member in Graph.MembersOf(network))
                if (session.View.Nodes.FirstOrDefault(n => session.TryGetDomainNode(n.Id, out BaseNode? domain) && ReferenceEquals(domain, member)) is { } view)
                    ids.Add(view.Id);
            return ids;
        }

        public static string DeleteHeadline(Network network) => $"Delete “{network.Name}”?";

        public static string DeleteMessage(int nodes, int links) =>
            $"Its {Counted(nodes, "node")} and their {Counted(links, "link")} are deleted too.";

        public void Dispose() {
            disposed = true;
            session.Graph.NetworksChanged -= OnGraphChanged;
            session.Graph.LogisticsUpdated -= OnGraphChanged;
            session.GraphCleared -= OnGraphChanged;
        }

        private void OnGraphChanged(object? sender, EventArgs e) {
            if (!disposed)
                Refresh();
        }

        public void Refresh() {
            Rows = [.. Graph.Networks
                .OrderBy(n => n.Kind)
                .ThenBy(n => n.Name, StringComparer.CurrentCultureIgnoreCase)
                .Select(RowFor)];
            OnPropertyChanged(nameof(Rows));
            OnPropertyChanged(nameof(IsEmpty));
            Refreshed?.Invoke(this, EventArgs.Empty);
        }

        private NetworkRow RowFor(Network network) {
            bool trains = network.Kind == NetworkKind.Train;
            int nodes = Graph.MembersOf(network).Count();
            NetworkCount? count = Graph.NetworkCounts.For(network);
            int? figure = trains ? count?.Trains : count?.Robots;
            string trailing = NetworkText.Nodes(nodes);
            string spoken = $"{network.Name}, {(trains ? "train" : "bot")} network, {trailing}";
            if (nodes > 0 && figure is int value) {
                string counted = trains ? NetworkText.Trains(value) : NetworkText.Robots(value);
                trailing += " · " + counted;
                spoken += ", " + counted;
            }
            return new NetworkRow(network, network.Name, trains, trailing, spoken);
        }

        private static string Counted(int n, string word) => n.ToString(DisplayCulture.Format) + " " + word + (n == 1 ? "" : "s");
    }
}
