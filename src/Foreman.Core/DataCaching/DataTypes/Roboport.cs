using System.Globalization;

namespace Foreman.DataCaching.DataTypes {
    public interface IRoboport : IDataObjectBase {
        double ChargingWatts { get; }
        int ChargingStations { get; }
        double LogisticsRadius { get; }
    }

    internal class RoboportPrototype(DataCache dCache, string name, string friendlyName, double chargingWatts) : DataObjectBasePrototype(dCache, name, friendlyName, "-"), IRoboport {
        public double ChargingWatts { get; } = chargingWatts;
        public int ChargingStations { get; set; }
        public double LogisticsRadius { get; set; }

        public override string ToString() { return string.Format(CultureInfo.InvariantCulture, "Roboport: {0}", Name); }
    }
}
