namespace Foreman.Models.Networks {
    public sealed class Network {
        internal Network(int id, NetworkKind kind, string name) {
            Id = id;
            Kind = kind;
            Name = name;
        }

        public int Id { get; }
        public NetworkKind Kind { get; }
        public string Name { get; internal set; }
        public double? RoundTripSeconds { get; internal set; }
        public double? FlightDistanceTiles { get; internal set; }
        public int? FixedTrains { get; internal set; }
        public int? FixedRobots { get; internal set; }
        public int Locomotives { get; internal set; } = 1;
        public int Wagons { get; internal set; } = 4;

        public double? Figure => Kind == NetworkKind.Train ? RoundTripSeconds : FlightDistanceTiles;
        public int? FixedCount => Kind == NetworkKind.Train ? FixedTrains : FixedRobots;
    }
}
