using Foreman.DataCaching;
using Foreman.DataCaching.DataTypes;
using Foreman.Graph;
using Foreman.Models;
using Foreman.Models.Nodes;
using System.Drawing;

namespace Foreman.Mac.UiTests.support {
    internal static class InserterNodes {
        public const string FastInserter = "fast-inserter";

        public static NodeId Create(IProductionGraphEditor editor, DataCache cache, string recipe, string assembler, Point at) {
            NodeId id = editor.CreateRecipeNode(new RecipeQualityPair(cache.Recipes[recipe], cache.DefaultQuality!), at);
            RecipeNodeController controller = Controller(editor, id);
            controller.SetAssembler(new AssemblerQualityPair(cache.Assemblers[assembler], cache.DefaultQuality!));
            return id;
        }

        public static RecipeNodeController Controller(IProductionGraphEditor editor, NodeId id) =>
            editor.RequestNodeController(id) as RecipeNodeController ?? throw new System.InvalidOperationException("Recipe node has no controller.");

        public static RecipeNode Domain(IProductionGraphSession session, NodeId id) {
            session.TryGetDomainNode(id, out BaseNode? node);
            return (RecipeNode)node!;
        }

        public static void Solve(ProductionGraph graph, RecipeNode node, double buildings) {
            node.SetSolvedRate(buildings / node.CraftingFactoryRate());
            node.SolveState = NodeSolveState.Current;
            graph.RecomputeLogistics();
        }
    }
}
