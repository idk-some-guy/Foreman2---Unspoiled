using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Models;
using Foreman.Models.Logistics;
using System.Collections.Generic;

namespace Foreman.App.Services {
    internal static class LogisticsDefaults {
        public static void Seed(ProductionGraph graph, DataCache cache, AppSettings settings) =>
            graph.SeedLogisticsDefaults(cache, settings.DefaultBelt, settings.DefaultInserter, settings.DefaultPump, settings.DefaultFluidTransport);

        public static void Apply(IProductionGraphEditor editor, DataCache cache, AppSettings settings) =>
            editor.SetLogisticsDefaults(
                ResolveBelt(cache, settings.DefaultBelt)?.Name,
                ResolveInserter(cache, settings.DefaultInserter)?.Name,
                ResolvePump(cache, settings.DefaultPump)?.Name,
                settings.DefaultFluidTransport);

        public static void Capture(ProductionGraph graph, DataCache cache, AppSettings settings) {
            if (!cache.HasLogisticsData)
                return;
            settings.DefaultBelt = Merge(settings.DefaultBelt, graph.DefaultBelt, cache.Belts, LogisticsMath.Slowest(cache.Belts.Values));
            settings.DefaultInserter = Merge(settings.DefaultInserter, graph.DefaultInserter, cache.Inserters, LogisticsMath.Slowest(cache.Inserters.Values));
            settings.DefaultPump = Merge(settings.DefaultPump, graph.DefaultPump, cache.Pumps, LogisticsMath.Slowest(cache.Pumps.Values));
            settings.DefaultFluidTransport = graph.DefaultFluidTransport;
        }

        private static string? Merge<T>(string? stored, T? graphDefault, IReadOnlyDictionary<string, T> available, T? slowest) where T : class, IDataObjectBase {
            if (graphDefault is null)
                return stored;
            bool storedMissing = stored is not null && !available.ContainsKey(stored);
            return storedMissing && graphDefault == slowest ? stored : Canonical(graphDefault, slowest);
        }

        public static IBelt? ResolveBelt(DataCache cache, string? name) =>
            name is not null && cache.Belts.TryGetValue(name, out IBelt? belt) ? belt : LogisticsMath.Slowest(cache.Belts.Values);

        public static IInserter? ResolveInserter(DataCache cache, string? name) =>
            name is not null && cache.Inserters.TryGetValue(name, out IInserter? inserter) ? inserter : LogisticsMath.Slowest(cache.Inserters.Values);

        public static IPump? ResolvePump(DataCache cache, string? name) =>
            name is not null && cache.Pumps.TryGetValue(name, out IPump? pump) ? pump : LogisticsMath.Slowest(cache.Pumps.Values);

        public static string? Canonical(IDataObjectBase? chosen, IDataObjectBase? slowest) =>
            chosen is null || chosen == slowest ? null : chosen.Name;
    }
}
