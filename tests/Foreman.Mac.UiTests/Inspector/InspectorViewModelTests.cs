using Foreman.Graph;
using Foreman.Mac.ViewModels;
using Foreman.Models;
using System.Collections.Generic;
using System.Drawing;
using Xunit;

namespace Foreman.Mac.UiTests.Inspector {
    public class InspectorViewModelTests {
        private sealed class FakeLink(int value) : INodeLinkViewModel {
            public LinkId Id { get; } = new(value, 1);
            public NodeId SupplierId => default;
            public NodeId ConsumerId => default;
            public ItemQualityPair Item => default;
            public double Throughput => 0;
            public NodeDirection SupplierDirection => NodeDirection.Up;
            public NodeDirection ConsumerDirection => NodeDirection.Up;
            public bool IsValid => true;
            public LinkRouting Routing => LinkRouting.Rounded;
            public IReadOnlyList<Point> Waypoints => [];
        }

        [Fact]
        public void SingleLink_SelectsLinkSegmentAndShows() {
            var vm = new InspectorViewModel();
            var link = new FakeLink(1);
            vm.SetLinkSelection([link]);
            Assert.Same(link, vm.Link);
            Assert.True(vm.HasLink);
            Assert.False(vm.HasNode);
            Assert.Equal(InspectorSegment.Link, vm.Segment);
            Assert.True(vm.IsVisible);
            Assert.False(vm.ShowsNetworksList);
            Assert.False(vm.ShowsSeveralLinks);
            vm.SetLinkSelection([]);
            Assert.False(vm.IsVisible);
            Assert.True(vm.ShowsNetworksList);
        }

        [Fact]
        public void SeveralLinks_ShowTheCount() {
            var vm = new InspectorViewModel();
            vm.SetLinkSelection([new FakeLink(1), new FakeLink(2), new FakeLink(3)]);
            Assert.Null(vm.Link);
            Assert.True(vm.ShowsSeveralLinks);
            Assert.Equal("3 links selected", vm.SeveralLinksText);
            Assert.False(vm.ShowsNetworksList);
            Assert.True(vm.IsVisible);
        }

        [Fact]
        public void LinkAndNodeTogether_KeepTheNodeSegment() {
            var vm = new InspectorViewModel();
            vm.SetSelection([FakeNodes.Recipe()]);
            vm.SetLinkSelection([new FakeLink(1)]);
            Assert.Null(vm.Link);
            Assert.Equal(InspectorSegment.Recipe, vm.Segment);
        }

        [Fact]
        public void EmptySelection_HasNoNodeAndIsHidden() {
            var vm = new InspectorViewModel();
            vm.SetSelection([]);
            Assert.False(vm.HasNode);
            Assert.False(vm.IsVisible);
        }

        [Fact]
        public void SingleRecipeNode_SelectsRecipeSegmentAndShows() {
            var vm = new InspectorViewModel();
            vm.SetSelection([FakeNodes.Recipe()]);
            Assert.True(vm.HasNode);
            Assert.Equal(InspectorSegment.Recipe, vm.Segment);
            Assert.True(vm.IsVisible);
        }

        [Fact]
        public void SinglePassthroughNode_SelectsFlowSegment() {
            var vm = new InspectorViewModel();
            vm.SetSelection([FakeNodes.Passthrough()]);
            Assert.Equal(InspectorSegment.Flow, vm.Segment);
        }

        [Fact]
        public void MultiSelection_HasNoSingleNode_ButStaysVisible() {
            var vm = new InspectorViewModel();
            vm.SetSelection([FakeNodes.Recipe(), FakeNodes.Passthrough(), FakeNodes.Recipe()]);
            Assert.Null(vm.Node);
            Assert.True(vm.IsVisible);
        }

        [Fact]
        public void Pinned_StaysVisibleWithEmptySelection() {
            var vm = new InspectorViewModel { IsPinned = true };
            vm.SetSelection([]);
            Assert.True(vm.IsVisible);
        }

        [Fact]
        public void ShowOverride_MakesVisibleAndClearsWhenSelectionClears() {
            var vm = new InspectorViewModel();
            vm.ShowOverride = true;
            Assert.True(vm.IsVisible);
            vm.ShowOverride = false;
            vm.SetSelection([]);
            Assert.False(vm.IsVisible);
        }

        [Fact]
        public void IsVisible_RaisesPropertyChangedOnEveryTransition() {
            var vm = new InspectorViewModel();
            int raised = 0;
            vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(InspectorViewModel.IsVisible)) raised++; };
            vm.SetSelection([FakeNodes.Recipe()]);
            vm.SetSelection([]);
            vm.IsPinned = true;
            Assert.Equal(3, raised);
        }
    }
}
