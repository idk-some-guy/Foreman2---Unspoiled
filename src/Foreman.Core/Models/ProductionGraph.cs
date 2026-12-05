using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Models;
using Foreman.Models.Logistics;
using Foreman.Models.Networks;
using Foreman.Models.Nodes;
using Foreman.Models.Research;
using Foreman.Models.Solver;
using Foreman.Serialization;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;

namespace Foreman {
    public enum NodeType { Supplier, Consumer, Passthrough, Recipe, Spoil, Plant, Network, RocketSilo }
    public enum LinkType { Input, Output }

    public class NodeEventArgs(BaseNode node) : EventArgs {
        public BaseNode Node { get; } = node;
    }
    public class NodeReplacedEventArgs(BaseNode oldNode, BaseNode newNode, int removedLinkCount) : EventArgs {
        public BaseNode Old { get; } = oldNode;
        public BaseNode New { get; } = newNode;
        public int RemovedLinkCount { get; } = removedLinkCount;
    }
    public class NodeLinkEventArgs(NodeLink link) : EventArgs {
        public NodeLink Link { get; } = link;
    }

    public partial class ProductionGraph {
        public class NewNodeBatch {
            public List<BaseNode> NewNodes { get; } = [];
            public List<NodeLink> NewLinks { get; } = [];
        }

        //public DataCache DCache { get; private set; }

        public enum RateUnit { Per1Sec, Per1Min, Per5Min, Per10Min, Per30Min, Per1Hour };//, Per6Hour, Per12Hour, Per24Hour }
        public static readonly string[] RateUnitNames = ["1 sec", "1 min", "5 min", "10 min", "30 min", "1 hour"]; //, "6 hours", "12 hours", "24 hours" };
        private static readonly float[] RateMultiplier = [1f, 60f, 300f, 600f, 1800f, 3600f]; //, 21600f, 43200f, 86400f };

        private RateUnit selectedRateUnit;
        public RateUnit SelectedRateUnit { get => selectedRateUnit; set { selectedRateUnit = value; Bump(); } }
        public static float RateMultiplierFor(RateUnit unit) => RateMultiplier[(int)unit];
        public float GetRateMultipler() { return RateMultiplier[(int)SelectedRateUnit]; } //the amount of assemblers required will be multipled by the rate multipler when displaying.
        public string GetRateName() { return RateUnitNames[(int)SelectedRateUnit]; }

        public NodeDirection DefaultNodeDirection { get; set; }
        public bool DefaultToSimplePassthroughNodes { get; set; }

        public const double MaxSetFlow = 1e7; //10 million (per second) item flow should be enough for pretty much everything with a generous helping of 'oh god thats way too much!'
        public const double MaxFactories = 1e6; //1 million factories should be good enough as well. NOTE: the auto values can go higher, you just cant set more than 1 million on the manual setting.
        public const double MaxTiles = 1e7; //10 million tiles for planting should be good enough
        public const double MaxInventorySlots = 1e6; // 1 million inventory slots for spoiling should be good enough
        private const int XBorder = 200;
        private const int YBorder = 200;

        public bool PauseUpdates { get; set; }
        private bool pullOutputNodes;
        private double pullOutputNodesPower;
        private double lowPriorityPower;
        public bool PullOutputNodes { get => pullOutputNodes; set { pullOutputNodes = value; Bump(); } } //if true, the solver will add a 'pull' for output nodes so as to prioritize them over lowering factory count. WARNING: this can lead to '0' solutions if there is any production path that can go to infinity (aka: ensure enough nodes are constrained!)
        public double PullOutputNodesPower { get => pullOutputNodesPower; set { pullOutputNodesPower = value; Bump(); } }
        public double LowPriorityPower { get => lowPriorityPower; set { lowPriorityPower = value; Bump(); } } //this is the multiplier of the factory cost function for low priority nodes. aka: low priority recipes will be picked if the alternative involves this much more factories (10,000 is a nice value here)
        public bool EnableExtraProductivityForNonMiners { get; set; }

        public AssemblerSelector AssemblerSelector { get; private set; }
        public ModuleSelector ModuleSelector { get; private set; }
        public FuelSelector FuelSelector { get; private set; }

        public IEnumerable<BaseNode> Nodes => nodes;
        public IEnumerable<NodeLink> NodeLinks => nodeLinks;
        public HashSet<int>? SerializeNodeIdSet { get; set; } //if this isnt null then the serialized production graph will only contain these nodes (and links between them)

        internal (IReadOnlyCollection<BaseNode> nodes, IReadOnlyCollection<NodeLink> links, IReadOnlyCollection<Network> networks) GetFragmentForSerialization() {
            if (SerializeNodeIdSet is null)
                return (nodes, nodeLinks, networks);
            var includedNodes = new HashSet<BaseNode>(nodes.Where(node => SerializeNodeIdSet.Contains(node.NodeID)));
            var includedLinks = new HashSet<NodeLink>();
            foreach (NodeLink link in nodeLinks) {
                if (includedNodes.Contains(link.ConsumerNode) && includedNodes.Contains(link.SupplierNode))
                    includedLinks.Add(link);
            }
            Network[] referenced = [.. includedNodes.OfType<NetworkNode>().Select(n => n.Network).OfType<Network>().Distinct().OrderBy(n => n.Id)];
            return (includedNodes, includedLinks, referenced);
        }

        //editing this value will require the entire graph to be updated as any recipe nodes on it will possibly change the number of products and possibly cause a cascade of removed links
        private uint maxQualitySteps;
        public uint MaxQualitySteps {
            get { return maxQualitySteps; }
            set {
                if (value != maxQualitySteps) {
                    maxQualitySteps = value;
                    foreach (BaseNode node in nodes) {
                        if (node is RecipeNode rnode)
                            rnode.MaxQualitySteps = maxQualitySteps;
                    }
                }
            }
        }

        public IQuality? DefaultAssemblerQuality { get; set; }

        public event EventHandler<NodeEventArgs>? NodeAdded;
        public event EventHandler<NodeEventArgs>? NodeDeleted;
        public event EventHandler<NodeReplacedEventArgs>? NodeReplaced;
        public event EventHandler<NodeLinkEventArgs>? LinkAdded;
        public event EventHandler<NodeLinkEventArgs>? LinkDeleted;
        public event EventHandler<EventArgs>? NodeValuesUpdated;
        public event EventHandler? GraphCleared;
        public event EventHandler? NetworksChanged;

        internal event EventHandler? NodeMutated;
        internal void NotifyNodeMutated() {
            Bump();
            NodeMutated?.Invoke(this, EventArgs.Empty);
        }

        public ResearchState Research {
            get;
            set {
                ArgumentNullException.ThrowIfNull(value);
                if (field.Equals(value))
                    return;
                field = value;
                foreach (BaseNode node in nodes)
                    if (node is RecipeNode recipeNode)
                        recipeNode.OnResearchChanged();
                foreach (NodeLink link in nodeLinks.Where(l => l.HasFixed)) {
                    link.SupplierNode.UpdateState();
                    link.ConsumerNode.UpdateState();
                }
                foreach (BaseNode node in nodes)
                    if (node is NetworkNode { Network.FixedCount: not null } or RocketSiloNode { HasCargo: true, RateType: RateType.Manual })
                        node.UpdateState();
                NotifyNodeMutated();
                UpdateNodeValues();
            }
        } = ResearchState.None;

        public event EventHandler? LogisticsUpdated;
        internal DataCache? LogisticsCache { get; private set; }

        private IBelt? defaultBelt;
        private IInserter? defaultInserter;
        private IPump? defaultPump;
        private TransportKind defaultFluidTransport = TransportKind.Pipeline;
        private IBelt? seededBelt;
        private IInserter? seededInserter;
        private IPump? seededPump;
        private TransportKind seededFluid = TransportKind.Pipeline;

        public IBelt? DefaultBelt {
            get => defaultBelt;
            set {
                if (defaultBelt == value)
                    return;
                defaultBelt = value;
                NotifyDefaultChanged(LinkEndsWhere(l => l.Belt is null && l.HasFixed));
            }
        }

        public IInserter? DefaultInserter {
            get => defaultInserter;
            set {
                if (defaultInserter == value)
                    return;
                defaultInserter = value;
                NotifyDefaultChanged(nodes.OfType<RecipeNode>().Where(n => n.UsesDefaultInserterWithFixedCount()));
            }
        }

        public IPump? DefaultPump {
            get => defaultPump;
            set {
                if (defaultPump == value)
                    return;
                defaultPump = value;
                NotifyDefaultChanged(LinkEndsWhere(l => l.Pump is null && l.HasFixed));
            }
        }

        public TransportKind DefaultFluidTransport {
            get => defaultFluidTransport;
            set {
                RequireFluidTransport(value);
                if (defaultFluidTransport == value)
                    return;
                defaultFluidTransport = value;
                NotifyDefaultChanged(LinkEndsWhere(l => l.Transport is null && l.Item.Item is IFluid && l.FixedPumps is not null));
            }
        }

        internal void ApplyLoadedLogisticsDefaults(IBelt? belt, IInserter? inserter, IPump? pump, TransportKind? fluid) {
            defaultBelt = belt ?? defaultBelt;
            defaultInserter = inserter ?? defaultInserter;
            defaultPump = pump ?? defaultPump;
            if (fluid is TransportKind.Pipeline or TransportKind.Pumped)
                defaultFluidTransport = fluid.Value;
        }

        public void SeedLogisticsDefaults(DataCache cache, string? belt, string? inserter, string? pump, TransportKind fluid) {
            ArgumentNullException.ThrowIfNull(cache);
            RequireFluidTransport(fluid);
            LogisticsCache = cache;
            defaultBelt = belt is not null && cache.Belts.TryGetValue(belt, out IBelt? b) ? b : LogisticsMath.Slowest(cache.Belts.Values);
            defaultInserter = inserter is not null && cache.Inserters.TryGetValue(inserter, out IInserter? i) ? i : LogisticsMath.Slowest(cache.Inserters.Values);
            defaultPump = pump is not null && cache.Pumps.TryGetValue(pump, out IPump? p) ? p : LogisticsMath.Slowest(cache.Pumps.Values);
            defaultFluidTransport = fluid;
            (seededBelt, seededInserter, seededPump, seededFluid) = (defaultBelt, defaultInserter, defaultPump, defaultFluidTransport);
            NetworkFigures = NetworkFigures.From(cache);
        }

        public NetworkFigures NetworkFigures { get; internal set; } = NetworkFigures.None;

        public LogisticsReport Logistics { get; private set; } = LogisticsReport.Empty;

        public NetworkReport NetworkCounts { get; private set; } = NetworkReport.Empty;

        internal void RecomputeLogistics() {
            Logistics = LogisticsReport.Compute(this);
            NetworkCounts = NetworkReport.Compute(this);
            LogisticsUpdated?.Invoke(this, EventArgs.Empty);
        }

        internal void NotifyLogisticsChanged(bool affectsSolve, params IEnumerable<BaseNode> touched) {
            NotifyNodeMutated();
            if (!affectsSolve) {
                RecomputeLogistics();
                return;
            }
            foreach (BaseNode node in touched)
                node.UpdateState();
            UpdateNodeValues();
        }

        internal void SetLogisticsDefaults(IBelt? belt, IInserter? inserter, IPump? pump, TransportKind fluid) {
            RequireFluidTransport(fluid);
            if (defaultBelt == belt && defaultInserter == inserter && defaultPump == pump && defaultFluidTransport == fluid)
                return;
            bool beltChanged = defaultBelt != belt, pumpChanged = defaultPump != pump, inserterChanged = defaultInserter != inserter, fluidChanged = defaultFluidTransport != fluid;
            defaultBelt = belt;
            defaultInserter = inserter;
            defaultPump = pump;
            defaultFluidTransport = fluid;
            List<BaseNode> fixedUsers = [];
            if (beltChanged)
                fixedUsers.AddRange(LinkEndsWhere(l => l.Belt is null && l.HasFixed));
            if (pumpChanged)
                fixedUsers.AddRange(LinkEndsWhere(l => l.Pump is null && l.HasFixed));
            if (inserterChanged)
                fixedUsers.AddRange(nodes.OfType<RecipeNode>().Where(n => n.UsesDefaultInserterWithFixedCount()));
            if (fluidChanged)
                fixedUsers.AddRange(LinkEndsWhere(l => l.Transport is null && l.Item.Item is IFluid && l.FixedPumps is not null));
            NotifyDefaultChanged(fixedUsers);
        }

        private IEnumerable<BaseNode> LinkEndsWhere(Func<NodeLink, bool> predicate) =>
            nodeLinks.Where(predicate).SelectMany(l => new[] { l.SupplierNode, l.ConsumerNode });

        private void NotifyDefaultChanged(IEnumerable<BaseNode> fixedUsers) {
            BaseNode[] users = [.. fixedUsers.Distinct()];
            NotifyLogisticsChanged(users.Length > 0, users);
        }

        private static void RequireFluidTransport(TransportKind kind) {
            if (kind is not (TransportKind.Pipeline or TransportKind.Pumped))
                throw new ArgumentException($"{kind} is not a fluid transport.", nameof(kind));
        }

        public long Version { get; private set; }
        private void Bump() => Version++;


        public Rectangle Bounds {
            get {
                if (nodes.Count == 0)
                    return new Rectangle(0, 0, 0, 0);

                int xMin = int.MaxValue;
                int yMin = int.MaxValue;
                int xMax = int.MinValue;
                int yMax = int.MinValue;
                foreach (BaseNode node in nodes) {
                    xMin = Math.Min(xMin, node.Location.X);
                    xMax = Math.Max(xMax, node.Location.X);
                    yMin = Math.Min(yMin, node.Location.Y);
                    yMax = Math.Max(yMax, node.Location.Y);
                }

                return new Rectangle(xMin - XBorder, yMin - YBorder, xMax - xMin + (2 * XBorder), yMax - yMin + (2 * YBorder));
            }
        }

        private readonly HashSet<BaseNode> nodes;
        private readonly HashSet<NodeLink> nodeLinks;
        private readonly List<Network> networks = [];
        private int lastNodeID;
        private int lastNetworkID;

        public ProductionGraph() {
            DefaultNodeDirection = NodeDirection.Up;
            PullOutputNodes = false;
            PullOutputNodesPower = 10;
            LowPriorityPower = 4;

            nodes = [];
            nodeLinks = [];
            lastNodeID = 0;

            AssemblerSelector = new AssemblerSelector();
            ModuleSelector = new ModuleSelector();
            FuelSelector = new FuelSelector();
            Solver = new GraphSolveScheduler(this);
        }

        public BaseNodeController? RequestNodeController(BaseNode node) => nodes.Contains(node) ? node.Controller : null;

        private BaseNode SetupNodeOfType(BaseNode node, Point location) {
            node.Location = location;
            node.NodeDirection = DefaultNodeDirection;
            nodes.Add(node);
            node.UpdateState();
            Bump();
            NodeAdded?.Invoke(this, new NodeEventArgs(node));
            return node;
        }

        public ConsumerNode CreateConsumerNode(ItemQualityPair item, Point location) =>
            (ConsumerNode)SetupNodeOfType(new ConsumerNode(this, lastNodeID++, item), location);

        public SupplierNode CreateSupplierNode(ItemQualityPair item, Point location) =>
            (SupplierNode)SetupNodeOfType(new SupplierNode(this, lastNodeID++, item), location);

        public PassthroughNode CreatePassthroughNode(ItemQualityPair item, Point location) =>
            (PassthroughNode)SetupNodeOfType(new PassthroughNode(this, lastNodeID++, item), location);

        public SpoilNode CreateSpoilNode(ItemQualityPair inputItem, IItem outputItem, Point location) =>
            (SpoilNode)SetupNodeOfType(new SpoilNode(this, lastNodeID++, inputItem, outputItem), location);

        public PlantNode CreatePlantNode(IPlantProcess plantProcess, IQuality quality, Point location) =>
            (PlantNode)SetupNodeOfType(new PlantNode(this, lastNodeID++, plantProcess, quality), location);

        public NetworkNode CreateNetworkNode(Network network, Point location) {
            RequireNetwork(network);
            return AddNetworkNode(network, location);
        }

        internal NetworkNode CreateDetachedNetworkNode(Point location) => AddNetworkNode(null, location);

        private NetworkNode AddNetworkNode(Network? network, Point location) {
            var node = (NetworkNode)SetupNodeOfType(new NetworkNode(this, lastNodeID++, network), location);
            NetworksChanged?.Invoke(this, EventArgs.Empty);
            return node;
        }

        public RecipeNode CreateRecipeNode(RecipeQualityPair recipe, Point location) =>
            CreateRecipeNode(recipe, location, null);

        public RocketSiloNode CreateRocketSiloNode(RecipeQualityPair recipe, IRocketSilo silo, Point location) =>
            (RocketSiloNode)CreateRecipeNode(recipe, location, null, silo);

        private RecipeNode CreateRecipeNode(RecipeQualityPair recipe, Point location, Action<RecipeNode>? nodeSetupAction, IRocketSilo? silo = null) {
            if (DefaultAssemblerQuality is null)
                throw new InvalidOperationException(nameof(DefaultAssemblerQuality));
            RecipeNode node = silo is null ? new RecipeNode(this, lastNodeID++, recipe, DefaultAssemblerQuality) : new RocketSiloNode(this, lastNodeID++, recipe, DefaultAssemblerQuality, silo);
            node.Location = location;
            node.NodeDirection = DefaultNodeDirection;
            nodeSetupAction?.Invoke(node);
            if (nodeSetupAction == null) {
                var rnController = (RecipeNodeController)node.Controller;
                rnController.AutoSetAssembler();
                rnController.AutoSetAssemblerModules();
            }
            nodes.Add(node);
            node.UpdateInputsAndOutputs();
            Bump();
            NodeAdded?.Invoke(this, new NodeEventArgs(node));
            return node;
        }

        public NodeLink CreateLink(BaseNode supplier, BaseNode consumer, ItemQualityPair item, LinkRouting routing = LinkRouting.Rounded) =>
            CreateLink(supplier, consumer, item, routing, restoring: false);

        internal NodeLink CreateLink(BaseNode supplier, BaseNode consumer, ItemQualityPair item, LinkRouting routing, bool restoring) {
            if (supplier is NetworkNode && consumer is NetworkNode)
                throw new ArgumentException("Network nodes cannot link to each other.", nameof(consumer));
            bool supplierGives = supplier.CanGiveOutput(item) || (restoring && LinkChecker.IsRestorablePull(item, supplier, consumer));
            if (!nodes.Contains(supplier) || !nodes.Contains(consumer) || !supplierGives || !consumer.CanTakeInput(item))
                Trace.Fail(string.Format(CultureInfo.InvariantCulture, "Node link creation called with invalid parameters! consumer:{0}. supplier:{1}. item:{2}.", consumer, supplier, item));
            if (supplier.OutputLinks.Any(l => l.Item == item && l.ConsumerNode == consumer))
                return supplier.OutputLinks.First(l => l.Item == item && l.ConsumerNode == consumer);

            var link = new NodeLink(this, supplier, consumer, item, routing);
            supplier.OutputLinks.Add(link);
            consumer.InputLinks.Add(link);
            LinkChangeUpdateImpactedNodeStates(link, LinkType.Input);
            LinkChangeUpdateImpactedNodeStates(link, LinkType.Output);

            nodeLinks.Add(link);
            Bump();
            LinkAdded?.Invoke(this, new NodeLinkEventArgs(link));
            NotifyNetworksIfNetworkLink(link);
            return link;
        }

        internal NodeReplacement ReplaceRecipeNodeQuality(RecipeNode old, IQuality quality) {
            RecipeNode copy = CreateRecipeNode(new RecipeQualityPair(old.BaseRecipe.Recipe!, quality), old.Location, node => {
                if (node is RocketSiloNode silo && old is RocketSiloNode oldSilo)
                    silo.CopyCargoSettingsFrom(oldSilo);
                node.NodeDirection = old.NodeDirection;
                node.SelectedAssembler = old.SelectedAssembler;
                node.Fuel = old.Fuel;
                if (node.FuelRemains != old.FuelRemains)
                    node.SetBurntOverride(old.FuelRemains);
                node.AssemblerModulesAddRange(old.AssemblerModules);
                node.SelectedBeacon = old.SelectedBeacon;
                node.BeaconModulesAddRange(old.BeaconModules);
                node.BeaconCount = old.BeaconCount;
                node.BeaconsPerAssembler = old.BeaconsPerAssembler;
                node.BeaconsConst = old.BeaconsConst;
                node.NeighbourCount = old.NeighbourCount;
                node.ExtraProductivityBonus = old.ExtraProductivityBonus;
                node.LowPriority = old.LowPriority;
                node.RateType = old.RateType;
                node.DesiredSetValue = old.DesiredSetValue;
                node.KeyNode = old.KeyNode;
                node.KeyNodeTitle = old.KeyNodeTitle;
            }, (old as RocketSiloNode)?.Silo);
            int removed = 0;
            foreach (NodeLink link in old.InputLinks.Concat(old.OutputLinks).Distinct().ToList()) {
                BaseNode supplier = link.SupplierNode == old ? copy : link.SupplierNode;
                BaseNode consumer = link.ConsumerNode == old ? copy : link.ConsumerNode;
                if (LinkChecker.IsPossibleConnection(link.Item, supplier, consumer))
                    CreateLink(supplier, consumer, link.Item, link.Routing).Waypoints = [.. link.Waypoints];
                else
                    removed++;
            }

            NodeReplaced?.Invoke(this, new NodeReplacedEventArgs(old, copy, removed));
            DeleteNode(old);
            return new NodeReplacement(old, copy, removed);
        }

        public void DeleteNode(BaseNode node) {
            if (!nodes.Contains(node))
                Trace.Fail(string.Format(CultureInfo.InvariantCulture, "Node deletion called on a node ({0}) that isnt part of the graph!", node));

            foreach (NodeLink link in node.InputLinks.ToList())
                DeleteLink(link);
            foreach (NodeLink link in node.OutputLinks.ToList())
                DeleteLink(link);

            nodes.Remove(node);
            Bump();
            NodeDeleted?.Invoke(this, new NodeEventArgs(node));
            if (node is NetworkNode)
                NetworksChanged?.Invoke(this, EventArgs.Empty);
        }

        public void DeleteNodes(IEnumerable<BaseNode> nodesToDelete) {
            foreach (BaseNode node in nodesToDelete.ToList())
                DeleteNode(node);
        }

        public void DeleteLink(NodeLink link) {
            if (!nodeLinks.Contains(link))
                Trace.Fail(string.Format(CultureInfo.InvariantCulture, "Link deletion called with a link that isnt part of the graph!"));

            link.ConsumerNode.InputLinks.Remove(link);
            link.SupplierNode.OutputLinks.Remove(link);
            LinkChangeUpdateImpactedNodeStates(link, LinkType.Input);
            LinkChangeUpdateImpactedNodeStates(link, LinkType.Output);

            nodeLinks.Remove(link);
            Bump();
            LinkDeleted?.Invoke(this, new NodeLinkEventArgs(link));
            NotifyNetworksIfNetworkLink(link);
        }

        private void NotifyNetworksIfNetworkLink(NodeLink link) {
            if (link.NetworkEnd is not null)
                NetworksChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ClearGraph() {
            foreach (BaseNode node in nodes.ToList())
                DeleteNode(node);

            Research = ResearchState.None;
            (defaultBelt, defaultInserter, defaultPump, defaultFluidTransport) = (seededBelt, seededInserter, seededPump, seededFluid);
            SerializeNodeIdSet = null;
            lastNodeID = 0;
            networks.Clear();
            lastNetworkID = 0;
            Bump();
            GraphCleared?.Invoke(this, EventArgs.Empty);
            NetworksChanged?.Invoke(this, EventArgs.Empty);
        }

        public void UpdateNodeMaxQualities() {
            Bump();
            foreach (var rnode in nodes.OfType<RecipeNode>()) {
                rnode.UpdateInputsAndOutputs(true);
                rnode.UpdateState();
            }
        }

        public void UpdateNodeStates(bool markAllAsDirty) {
            if (markAllAsDirty)
                Bump();
            foreach (BaseNode node in nodes)
                node.UpdateState(markAllAsDirty);
        }

        public IEnumerable<BaseNode> GetSuppliers(ItemQualityPair item) {
            foreach (BaseNode node in Nodes)
                if (node.Outputs.Contains(item))
                    yield return node;
        }

        public IEnumerable<BaseNode> GetConsumers(ItemQualityPair item) {
            foreach (BaseNode node in Nodes)
                if (node.Inputs.Contains(item))
                    yield return node;
        }

        public IEnumerable<IEnumerable<BaseNode>> GetConnectedNodeGroups(bool includeCleanComponents) =>
            GetConnectedComponents(includeCleanComponents);

        private List<HashSet<BaseNode>> GetConnectedComponents(bool includeCleanComponents) //used to break the graph into groups (in case there are multiple disconnected groups) for simpler solving. Clean components refer to node groups where all the nodes inside the group havent had any changes since last solve operation
        {
            //there is an optimized solution for connected components where we keep track of the various groups and modify them as each node/link is added/removed, but testing shows that this calculation below takes under 1ms even for larg 1000+ node graphs, so why bother.


            HashSet<BaseNode> unvisitedNodes = [.. nodes];

            List<HashSet<BaseNode>> connectedComponents = [];

            while (unvisitedNodes.Count > 0) {
                HashSet<BaseNode> newSet = [];
                bool allClean = true;

                HashSet<BaseNode> toVisitNext = [unvisitedNodes.First()];

                while (toVisitNext.Count > 0) {
                    BaseNode currentNode = toVisitNext.First();
                    allClean &= currentNode.IsClean;

                    foreach (NodeLink link in currentNode.InputLinks)
                        if (unvisitedNodes.Contains(link.SupplierNode))
                            toVisitNext.Add(link.SupplierNode);

                    foreach (NodeLink link in currentNode.OutputLinks)
                        if (unvisitedNodes.Contains(link.ConsumerNode))
                            toVisitNext.Add(link.ConsumerNode);

                    if (currentNode is NetworkNode { Network: { } network })
                        foreach (NetworkNode member in MembersOf(network))
                            if (unvisitedNodes.Contains(member))
                                toVisitNext.Add(member);

                    newSet.Add(currentNode);
                    toVisitNext.Remove(currentNode);
                    unvisitedNodes.Remove(currentNode);
                }

                if (!allClean || includeCleanComponents)
                    connectedComponents.Add(newSet);
            }
            return connectedComponents;
        }

        public IReadOnlyList<Network> Networks => networks;

        public Network CreateNetwork(NetworkKind kind, string? name = null) {
            string trimmed = name?.Trim() ?? "";
            if (trimmed.Length == 0) {
                string prefix = kind == NetworkKind.Train ? "Train network " : "Bot network ";
                int n = 1;
                while (NetworkNameTaken(kind, prefix + n.ToString(CultureInfo.InvariantCulture)))
                    n++;
                trimmed = prefix + n.ToString(CultureInfo.InvariantCulture);
            } else if (NetworkNameTaken(kind, trimmed)) {
                int n = 2;
                while (NetworkNameTaken(kind, trimmed + " " + n.ToString(CultureInfo.InvariantCulture)))
                    n++;
                trimmed += " " + n.ToString(CultureInfo.InvariantCulture);
            }
            var network = new Network(lastNetworkID++, kind, trimmed);
            networks.Add(network);
            NotifyNodeMutated();
            NetworksChanged?.Invoke(this, EventArgs.Empty);
            return network;
        }

        public bool RenameNetwork(Network network, string name) {
            RequireNetwork(network);
            string trimmed = name.Trim();
            if (trimmed.Length == 0 || networks.Any(x => x != network && x.Kind == network.Kind && string.Equals(x.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
                return false;
            if (network.Name == trimmed)
                return true;
            network.Name = trimmed;
            NotifyNodeMutated();
            NetworksChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }

        public void DeleteNetwork(Network network) {
            RequireNetwork(network);
            DeleteNodes(MembersOf(network));
            networks.Remove(network);
            NotifyNodeMutated();
            NetworksChanged?.Invoke(this, EventArgs.Empty);
        }

        public void SetNetworkFigure(Network network, double? value) {
            RequireNetwork(network);
            double? clamped = ClampFigure(network.Kind, value);
            if (network.Figure == clamped)
                return;
            if (network.Kind == NetworkKind.Train)
                network.RoundTripSeconds = clamped;
            else
                network.FlightDistanceTiles = clamped;
            NotifyNetworkLogisticsChanged(network, network.FixedCount is not null);
        }

        public void SetNetworkLayout(Network network, int locomotives, int wagons) {
            RequireNetwork(network);
            int clampedLocomotives = ClampLocomotives(locomotives), clampedWagons = ClampWagons(wagons);
            if (network.Locomotives == clampedLocomotives && network.Wagons == clampedWagons)
                return;
            network.Locomotives = clampedLocomotives;
            network.Wagons = clampedWagons;
            NotifyNetworkLogisticsChanged(network, network.FixedCount is not null);
        }

        public void SetNetworkFixed(Network network, int? count) {
            RequireNetwork(network);
            int? clamped = ClampFixed(network.Kind, count);
            if (network.FixedCount == clamped)
                return;
            bool fixedBefore = network.FixedCount is not null;
            if (network.Kind == NetworkKind.Train)
                network.FixedTrains = clamped;
            else
                network.FixedRobots = clamped;
            NotifyNetworkLogisticsChanged(network, fixedBefore || clamped is not null);
        }

        private static double? ClampFigure(NetworkKind kind, double? value) => value is double v ? Math.Clamp(v, 1, kind == NetworkKind.Train ? 3600 : 10000) : null;
        private static int? ClampFixed(NetworkKind kind, int? count) => count is int n ? Math.Clamp(n, 1, kind == NetworkKind.Train ? 999 : 99999) : null;
        private static int ClampLocomotives(int locomotives) => Math.Clamp(locomotives, 1, 20);
        private static int ClampWagons(int wagons) => Math.Clamp(wagons, 1, 50);

        internal Network ResolveLoadedNetwork(NetworkSaveData data) {
            Network? existing = networks.FirstOrDefault(x => x.Kind == data.Kind && string.Equals(x.Name, data.Name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
                return existing;
            Network network = CreateNetwork(data.Kind, data.Name);
            if (network.Kind == NetworkKind.Train) {
                network.RoundTripSeconds = ClampFigure(network.Kind, data.RoundTripSeconds);
                network.FixedTrains = ClampFixed(network.Kind, data.FixedTrains);
            } else {
                network.FlightDistanceTiles = ClampFigure(network.Kind, data.FlightDistanceTiles);
                network.FixedRobots = ClampFixed(network.Kind, data.FixedRobots);
            }
            network.Locomotives = ClampLocomotives(data.Locomotives);
            network.Wagons = ClampWagons(data.Wagons);
            return network;
        }

        public IEnumerable<NetworkNode> MembersOf(Network network) =>
            nodes.OfType<NetworkNode>().Where(n => n.Network == network).OrderBy(n => n.NodeID);

        public IReadOnlyList<ItemQualityPair> ItemsOn(Network network) =>
            [.. MembersOf(network).SelectMany(n => n.InputLinks).Select(l => l.Item).Distinct()];

        public void MoveToNetwork(NetworkNode node, Network network) {
            RequireNetwork(network);
            Network? old = node.Network;
            if (old is not null && old.Kind != network.Kind)
                throw new ArgumentException("A node can only move between networks of the same kind.", nameof(network));
            if (old == network)
                return;
            node.Network = network;
            NetworksChanged?.Invoke(this, EventArgs.Empty);
            NotifyLogisticsChanged(true, node);
        }

        private bool NetworkNameTaken(NetworkKind kind, string name) =>
            networks.Any(x => x.Kind == kind && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));

        private void NotifyNetworkLogisticsChanged(Network network, bool affectsSolve) {
            NetworksChanged?.Invoke(this, EventArgs.Empty);
            NotifyLogisticsChanged(affectsSolve, MembersOf(network));
        }

        private void RequireNetwork(Network network) {
            if (!networks.Contains(network))
                throw new ArgumentException("The network is not part of this graph.", nameof(network));
        }

        public void UpdateNodeValues() {
            if (!PauseUpdates) {
                try {
                    if (SolveContext is null)
                        SolveNow();
                    else {
                        Solver.Request();
                        return;
                    }
                } catch (OverflowException ex) {
                    ErrorLogging.LogException(ex, "OptimizeGraphNodeValues overflow");
                }
            }
            RecomputeLogistics();
            NodeValuesUpdated?.Invoke(this, EventArgs.Empty); //called even if no changes have been made in order to re-draw the graph (since something required a node value update - link deletion? node addition? whatever)
        }

        internal void RaiseNodeValuesUpdated() {
            RecomputeLogistics();
            NodeValuesUpdated?.Invoke(this, EventArgs.Empty);
        }

        private static void LinkChangeUpdateImpactedNodeStates(NodeLink link, LinkType direction) //helper function to update all the impacted nodes after addition/removal of a given link. Basically we want to update any node connected to this link through passthrough nodes (or directly).
                {
            var visitedLinks = new HashSet<NodeLink>(); //to prevent a loop
            void Internal_UpdateLinkedNodes(NodeLink ilink) {
                if (visitedLinks.Contains(ilink))
                    return;
                visitedLinks.Add(ilink);

                if (direction == LinkType.Output) {
                    ilink.ConsumerNode.UpdateState();
                    if (ilink.ConsumerNode is PassthroughNode)
                        foreach (NodeLink secondaryLink in ilink.ConsumerNode.OutputLinks)
                            Internal_UpdateLinkedNodes(secondaryLink);
                } else {
                    ilink.SupplierNode.UpdateState();
                    if (ilink.SupplierNode is PassthroughNode)
                        foreach (NodeLink secondaryLink in ilink.SupplierNode.InputLinks)
                            Internal_UpdateLinkedNodes(secondaryLink);

                }
            }

            Internal_UpdateLinkedNodes(link);
        }

        //----------------------------------------------Save/Load JSON functions

        public NewNodeBatch InsertNodesFromDocument(
            DataCache cache,
            ProductionGraphSaveDocument document,
            bool applySolverSettings,
            LinkRouting defaultLinkRouting = LinkRouting.Rounded) {
            Bump();
            return GraphSaveLoader.LoadProductionGraph(this, cache, document, applySolverSettings, applyResearch: false, defaultLinkRouting);
        }

        public NewNodeBatch InsertNodesFromFragment(DataCache cache, string json, bool applySolverSettings, LinkRouting defaultLinkRouting = LinkRouting.Rounded) {
            Bump();
            ProductionGraphSaveDocument? document = GraphSaveCodec.ReadGraphPayload(json);
            return document is null ? new NewNodeBatch() : InsertNodesFromDocument(cache, document, applySolverSettings, defaultLinkRouting);
        }

        internal RecipeNode CreateRecipeNodeWithSetup(
            RecipeQualityPair recipe,
            Point location,
            Action<RecipeNode>? nodeSetupAction,
            IRocketSilo? silo = null) =>
            CreateRecipeNode(recipe, location, nodeSetupAction, silo);
    }
}
