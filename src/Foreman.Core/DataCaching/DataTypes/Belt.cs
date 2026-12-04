using System.Globalization;

namespace Foreman.DataCaching.DataTypes {
    public interface IBelt : IDataObjectBase {
        double ItemsPerSecond { get; }
    }

    internal class BeltPrototype(DataCache dCache, string name, string friendlyName, double itemsPerSecond) : DataObjectBasePrototype(dCache, name, friendlyName, "-"), IBelt {
        public double ItemsPerSecond { get; } = itemsPerSecond;

        public override string ToString() { return string.Format(CultureInfo.InvariantCulture, "Belt: {0}", Name); }
    }
}
