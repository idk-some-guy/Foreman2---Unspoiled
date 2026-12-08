using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.App.Canvas;
using Foreman.App.Canvas.Elements;
using Foreman.App.Views.Networks;
using Foreman.Models;
using Foreman.Models.Networks;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.App.Services {
    public enum AddKind { Item, Recipe, Network, NewNetwork, RocketSilo }

    public sealed record AddCandidate(AddKind Kind, IDataObjectBase? Entry, IItem? Item, IRecipe? Recipe, string Name, string KindLabel, Network? Network = null, NetworkKind? NewNetworkKind = null) {
        public string? Glyph => Kind switch {
            AddKind.Network => GlyphFor(Network!.Kind),
            AddKind.NewNetwork => GlyphFor(NewNetworkKind!.Value),
            AddKind.RocketSilo => "Kit.Glyph.Rocket.14",
            _ => null,
        };

        public string? Spoken => Kind switch {
            AddKind.Network or AddKind.RocketSilo => Name + ", " + char.ToLowerInvariant(KindLabel[0]) + KindLabel[1..].Replace(" · ", ", ", StringComparison.Ordinal),
            AddKind.NewNetwork => Name,
            _ => null,
        };

        private static string GlyphFor(NetworkKind kind) => kind == NetworkKind.Train ? "Kit.Glyph.Train.14" : "Kit.Glyph.Bots.14";
    }

    public sealed class AddCatalog {
        private readonly DataCache cache;
        private readonly AppSettings settings;

        public AddCatalog(DataCache cache, AppSettings settings) {
            this.cache = cache;
            this.settings = settings;
        }

        public bool ShowsQuality => cache.AvailableQualities.Count() > 1;

        public IQuality LowestQuality => RecipeQualityLock.LowestEnabled(cache);

        public IReadOnlyList<AddCandidate> Search(string query, AddScope scope, AddLinkContext? link, IReadOnlyList<Network>? networks = null, ProductionGraph? graph = null, int limit = 200) {
            string q = query.Trim();
            if (q.Length == 0 && link is null)
                return [];

            var rows = new List<(int tier, AddCandidate row)>();

            if (scope != AddScope.Recipes && link is null)
                foreach (IItem item in cache.Items.Values)
                    if (IsVisible(item) && Matches(item, q, out int itemTier))
                        rows.Add((itemTier, Candidate(item)));

            if (scope != AddScope.Items)
                foreach (IRecipe recipe in cache.Recipes.Values)
                    if (IsVisible(recipe) && (link is null || IsCompatible(recipe, link)) && Matches(recipe, q, out int recipeTier))
                        rows.Add((recipeTier, Candidate(recipe)));

            bool withNetworks = scope == AddScope.All && networks is not null && graph is not null;
            if (withNetworks && link is null)
                rows.AddRange(UnlinkedNetworkRows(q, networks!, graph!));

            List<AddCandidate> ordered = [.. rows.OrderBy(r => r.tier)
                                                 .ThenBy(r => r.row.Name, StringComparer.CurrentCultureIgnoreCase)
                                                 .ThenBy(r => r.row.Kind)
                                                 .Select(r => r.row)];
            if (withNetworks && link is not null)
                return [.. ordered.Take(limit), .. LinkedNetworkRows(q, link, networks!, graph!)];
            return [.. ordered.Take(limit)];
        }

        private static IEnumerable<(int tier, AddCandidate row)> UnlinkedNetworkRows(string q, IReadOnlyList<Network> networks, ProductionGraph graph) {
            foreach (Network network in networks)
                if (MatchesNetwork(network, q, out int tier))
                    yield return (tier, NetworkRow(network, graph, null));
            foreach (NetworkKind kind in new[] { NetworkKind.Train, NetworkKind.Bots })
                if (MatchesKindWords(kind, q, out int tier))
                    yield return (tier, NewNetworkRow(kind));
        }

        private IEnumerable<AddCandidate> LinkedNetworkRows(string q, AddLinkContext link, IReadOnlyList<Network> networks, ProductionGraph graph) {
            if (link.Item.Item is not IItem item)
                yield break;
            bool outputSide = link.NodeType == NewNodeType.Consumer;
            bool inputSide = link.NodeType == NewNodeType.Supplier;
            if (!outputSide && !inputSide)
                yield break;

            if (link.OriginElement is not NetworkNodeElement) {
                string? carries = inputSide ? item.FriendlyName : null;
                var networkRows = new List<(int tier, AddCandidate row)>();
                foreach (Network network in networks)
                    if ((outputSide ? CanCarry(network.Kind, item) : graph.ItemsOn(network).Contains(link.Item)) && MatchesNetwork(network, q, out int tier))
                        networkRows.Add((tier, NetworkRow(network, graph, carries)));
                foreach ((int _, AddCandidate row) in networkRows.OrderBy(r => r.tier).ThenBy(r => r.row.Name, StringComparer.CurrentCultureIgnoreCase))
                    yield return row;
            }
            if (!outputSide)
                yield break;

            if (link.OriginElement is not NetworkNodeElement)
                foreach (NetworkKind kind in new[] { NetworkKind.Train, NetworkKind.Bots }) {
                    AddCandidate row = NewNetworkRow(kind);
                    if (CanCarry(kind, item) && (MatchesKindWords(kind, q, out _) || MatchesText(row.Name, row.Name, q, out _)))
                        yield return row;
                }

            if (SiloRow(item, graph) is { } silo && MatchesText(silo.Name, silo.Name, q, out _))
                yield return silo;
        }

        private static bool MatchesNetwork(Network network, string q, out int tier) =>
            MatchesText(network.Name, network.Name, q, out tier) || MatchesKindWords(network.Kind, q, out tier);

        private static bool CanCarry(NetworkKind kind, IItem item) => kind == NetworkKind.Train || item is not IFluid;

        private AddCandidate? SiloRow(IItem item, ProductionGraph graph) {
            if (!item.IsLaunchable || graph.NetworkFigures.RocketLiftWeight is not double lift)
                return null;
            int perRocket = SiloMath.ItemsPerRocket(lift, item.Weight);
            if (perRocket <= 0)
                return null;
            IRecipe? recipe = cache.RocketSilos.Values.Select(s => cache.Recipes.GetValueOrDefault(s.FixedRecipe)).FirstOrDefault(r => r is not null);
            return recipe is null ? null : new AddCandidate(AddKind.RocketSilo, null, null, recipe, "Rocket silo", $"Cargo · {perRocket.ToString(DisplayCulture.Format)} per rocket");
        }

        private static AddCandidate NetworkRow(Network network, ProductionGraph graph, string? carries) =>
            new(AddKind.Network, null, null, null, network.Name,
                KindName(network.Kind) + " · " + (carries is null ? NetworkText.Nodes(graph.MembersOf(network).Count()) : "carries " + carries), network);

        private static AddCandidate NewNetworkRow(NetworkKind kind) =>
            new(AddKind.NewNetwork, null, null, null, kind == NetworkKind.Train ? "New Train Network" : "New Bot Network", KindName(kind), NewNetworkKind: kind);

        private static string KindName(NetworkKind kind) => kind == NetworkKind.Train ? "Train network" : "Bot network";

        private static bool MatchesKindWords(NetworkKind kind, string q, out int tier) {
            string[] words = kind == NetworkKind.Train ? ["train", "network"] : ["bot", "robot", "network"];
            tier = 1;
            return q.Length == 0 || words.Any(w => w.StartsWith(q, StringComparison.CurrentCultureIgnoreCase));
        }

        public bool IsCompatible(IRecipe recipe, AddLinkContext link) {
            if (link.Item.Item is not IItem keyItem)
                return false;
            bool includeConsumers = link.NodeType == NewNodeType.Consumer;
            bool includeSuppliers = link.NodeType == NewNodeType.Supplier;
            bool ignoreAssembler = settings.IgnoreAssemblerStatus;
            FRange range = link.TempRange;
            return (includeConsumers && recipe.IngredientSet.ContainsKey(keyItem) && (range.Ignore || recipe.IngredientTemperatureMap[keyItem].Contains(range))) ||
                   (includeSuppliers && recipe.ProductSet.ContainsKey(keyItem) && (range.Ignore || range.Contains(recipe.ProductTemperatureMap[keyItem]))) ||
                   (includeConsumers && keyItem.FuelsEntities.Count > 0 && recipe.Assemblers.Any(a => a.Fuels.Contains(keyItem) && (a.Enabled || ignoreAssembler))) ||
                   (includeSuppliers && keyItem.FuelOrigin is IItem fuelOrigin && recipe.Assemblers.Any(a => a.Fuels.Contains(fuelOrigin) && (a.Enabled || ignoreAssembler)));
        }

        public bool IsVisible(IDataObjectBase entry) {
            if (!entry.Available && !settings.ShowUnavailable)
                return false;
            if (!entry.Enabled && !settings.ShowHidden)
                return false;
            return entry is not IRecipe recipe || settings.IgnoreAssemblerStatus || recipe.Assemblers.Any(a => a.Enabled);
        }

        private static bool Matches(IDataObjectBase entry, string q, out int tier) => MatchesText(entry.LFriendlyName, entry.Name, q, out tier);

        private static bool MatchesText(string friendly, string name, string q, out int tier) {
            if (q.Length == 0) { tier = 1; return true; }
            if (friendly.StartsWith(q, StringComparison.CurrentCultureIgnoreCase)) { tier = 0; return true; }
            if (friendly.Contains(q, StringComparison.CurrentCultureIgnoreCase) || name.Contains(q, StringComparison.OrdinalIgnoreCase)) { tier = 1; return true; }
            tier = 2;
            return false;
        }

        public static AddCandidate Candidate(IDataObjectBase entry) => entry switch {
            IItem item => Candidate(item),
            IRecipe recipe => Candidate(recipe),
            _ => throw new ArgumentOutOfRangeException(nameof(entry)),
        };

        private static AddCandidate Candidate(IItem item) => new(AddKind.Item, item, item, null, item.FriendlyName, "item");
        private static AddCandidate Candidate(IRecipe recipe) => new(AddKind.Recipe, recipe, null, recipe, recipe.FriendlyName, "recipe");
    }
}
