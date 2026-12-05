using System.Globalization;

namespace Foreman.DataCaching.DataTypes {
    public interface ICargoWagon : IDataObjectBase {
        int Slots { get; }
    }

    internal class CargoWagonPrototype(DataCache dCache, string name, string friendlyName, int slots) : DataObjectBasePrototype(dCache, name, friendlyName, "-"), ICargoWagon {
        public int Slots { get; } = slots;

        public override string ToString() { return string.Format(CultureInfo.InvariantCulture, "Cargo wagon: {0}", Name); }
    }
}
