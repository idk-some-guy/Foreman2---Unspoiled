using System.Globalization;

namespace Foreman.DataCaching.DataTypes {
    public interface IFluidWagon : IDataObjectBase {
        double Capacity { get; }
    }

    internal class FluidWagonPrototype(DataCache dCache, string name, string friendlyName, double capacity) : DataObjectBasePrototype(dCache, name, friendlyName, "-"), IFluidWagon {
        public double Capacity { get; } = capacity;

        public override string ToString() { return string.Format(CultureInfo.InvariantCulture, "Fluid wagon: {0}", Name); }
    }
}
