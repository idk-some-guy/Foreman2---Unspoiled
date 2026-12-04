using System.Globalization;

namespace Foreman.DataCaching.DataTypes {
    public interface IPump : IDataObjectBase {
        double UnitsPerSecond { get; }
    }

    internal class PumpPrototype(DataCache dCache, string name, string friendlyName, double unitsPerSecond) : DataObjectBasePrototype(dCache, name, friendlyName, "-"), IPump {
        public double UnitsPerSecond { get; } = unitsPerSecond;

        public override string ToString() { return string.Format(CultureInfo.InvariantCulture, "Pump: {0}", Name); }
    }
}
