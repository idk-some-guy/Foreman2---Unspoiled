using System.Globalization;

namespace Foreman.DataCaching.DataTypes {
    public interface IInserter : IDataObjectBase {
        double RotationSpeed { get; }
        double ExtensionSpeed { get; }
        int StackSizeBonus { get; }
        bool Bulk { get; }
        bool UsesStackSizeBonus { get; }
        int MaxBeltStackSize { get; }
        double PickupDistance { get; }
        double DropDistance { get; }
    }

    internal class InserterPrototype(DataCache dCache, string name, string friendlyName) : DataObjectBasePrototype(dCache, name, friendlyName, "-"), IInserter {
        public double RotationSpeed { get; internal set; }
        public double ExtensionSpeed { get; internal set; }
        public int StackSizeBonus { get; internal set; }
        public bool Bulk { get; internal set; }
        public bool UsesStackSizeBonus { get; internal set; } = true;
        public int MaxBeltStackSize { get; internal set; } = 1;
        public double PickupDistance { get; internal set; }
        public double DropDistance { get; internal set; }

        public override string ToString() { return string.Format(CultureInfo.InvariantCulture, "Inserter: {0}", Name); }
    }
}
