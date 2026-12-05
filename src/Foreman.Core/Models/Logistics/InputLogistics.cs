using Foreman.DataCaching.DataTypes;

namespace Foreman.Models.Logistics {
    public sealed record InputLogistics(IInserter? Inserter, int? FixedInserters) {
        public static InputLogistics Auto { get; } = new(null, null);
    }
}
