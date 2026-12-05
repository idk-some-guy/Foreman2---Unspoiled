using System.Globalization;

namespace Foreman.DataCaching.DataTypes {
    public interface IRocketSilo : IDataObjectBase {
        int PartsPerRocket { get; }
        int? PartsStorageCap { get; }
        string FixedRecipe { get; }
        double? LiftWeight { get; }
        double? DerivedLaunchSeconds { get; }
        bool CraftsDuringLaunch { get; }
    }

    internal class RocketSiloPrototype(DataCache dCache, string name, string friendlyName) : DataObjectBasePrototype(dCache, name, friendlyName, "-"), IRocketSilo {
        public int PartsPerRocket { get; set; }
        public int? PartsStorageCap { get; set; }
        public string FixedRecipe { get; set; } = string.Empty;
        public double? LiftWeight { get; set; }
        public double? DerivedLaunchSeconds { get; set; }
        public bool CraftsDuringLaunch => PartsStorageCap is null || PartsStorageCap > PartsPerRocket;

        public override string ToString() { return string.Format(CultureInfo.InvariantCulture, "Rocket silo: {0}", Name); }
    }
}
