using System.Globalization;

namespace Foreman.DataCaching.DataTypes {
    public interface IRobot : IDataObjectBase {
        double SpeedTilesPerSecond { get; }
        int Payload { get; }
        double MaxEnergy { get; }
        double EnergyPerTile { get; }
        double IdleWatts { get; }
    }

    internal class RobotPrototype(DataCache dCache, string name, string friendlyName, double speedTilesPerSecond) : DataObjectBasePrototype(dCache, name, friendlyName, "-"), IRobot {
        public double SpeedTilesPerSecond { get; } = speedTilesPerSecond;
        public int Payload { get; set; } = 1;
        public double MaxEnergy { get; set; }
        public double EnergyPerTile { get; set; }
        public double IdleWatts { get; set; }

        public override string ToString() { return string.Format(CultureInfo.InvariantCulture, "Robot: {0}", Name); }
    }
}
