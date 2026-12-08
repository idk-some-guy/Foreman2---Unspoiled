using CommunityToolkit.Mvvm.ComponentModel;
using Foreman.Graph;
using Foreman.Models.Networks;
using System.Collections.Generic;
using System.Linq;

namespace Foreman.App.ViewModels {
    public enum InspectorSegment { Recipe, Flow, Link, Network, NetworkNode }

    public sealed partial class InspectorViewModel : ObservableObject {
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsVisible))]
        private bool isPinned;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsVisible))]
        private bool showOverride;

        //Rendered (scaled) pixels, not AppSettings.InspectorWidth's logical units
        [ObservableProperty]
        private double width = 300;

        public IReadOnlyList<INodeViewModel> Selection { get; private set; } = [];
        public INodeViewModel? Node => Selection.Count == 1 ? Selection[0] : null;
        public bool HasNode => Node is not null;
        public IReadOnlyList<INodeLinkViewModel> Links { get; private set; } = [];
        public INodeLinkViewModel? Link => Selection.Count == 0 && Links.Count == 1 ? Links[0] : null;
        public bool HasLink => Link is not null;
        public Network? OpenedNetwork { get; private set; }
        public bool OpenedFromList { get; private set; }
        public bool HasNetwork => OpenedNetwork is not null;
        public bool HasSegment => HasNode || HasLink || HasNetwork;
        public bool ShowsSeveralLinks => Selection.Count == 0 && Links.Count > 1 && !HasNetwork;
        public string SeveralLinksText => $"{Links.Count} links selected";
        public bool ShowsNetworksList => !HasSegment && !ShowsSeveralLinks;
        public InspectorSegment Segment => HasNetwork ? InspectorSegment.Network
            : HasLink ? InspectorSegment.Link
            : Node is IRecipeNodeViewModel ? InspectorSegment.Recipe
            : Node is INetworkNodeViewModel ? InspectorSegment.NetworkNode
            : InspectorSegment.Flow;
        public bool IsVisible => IsPinned || ShowOverride || Selection.Count > 0 || Links.Count > 0 || HasNetwork;

        public void OpenNetwork(Network network, bool fromList) {
            bool wasVisible = IsVisible;
            OpenedNetwork = network;
            OpenedFromList = fromList;
            NotifyNetworkState(wasVisible);
        }

        public void BackToList() {
            if (!HasNetwork)
                return;
            bool wasVisible = IsVisible;
            OpenedNetwork = null;
            OpenedFromList = false;
            NotifyNetworkState(wasVisible);
        }

        private void NotifyNetworkState(bool wasVisible) {
            OnPropertyChanged(nameof(OpenedNetwork));
            OnPropertyChanged(nameof(OpenedFromList));
            OnPropertyChanged(nameof(HasNetwork));
            OnPropertyChanged(nameof(Segment));
            NotifyLinkState();
            if (wasVisible != IsVisible)
                OnPropertyChanged(nameof(IsVisible));
        }

        public void SetSelection(IReadOnlyList<INodeViewModel> nodes) {
            bool wasVisible = IsVisible;
            if (nodes.Count > 0 && !nodes.SequenceEqual(Selection))
                CloseNetworkSilently();
            Selection = nodes;
            CloseCanvasNetworkWhenDeselected();
            OnPropertyChanged(nameof(Selection));
            OnPropertyChanged(nameof(Node));
            OnPropertyChanged(nameof(HasNode));
            OnPropertyChanged(nameof(Segment));
            NotifyLinkState();
            if (wasVisible != IsVisible)
                OnPropertyChanged(nameof(IsVisible));
        }

        public void SetLinkSelection(IReadOnlyList<INodeLinkViewModel> links) {
            bool wasVisible = IsVisible;
            if (links.Count > 0 && !links.SequenceEqual(Links))
                CloseNetworkSilently();
            Links = links;
            CloseCanvasNetworkWhenDeselected();
            OnPropertyChanged(nameof(Node));
            OnPropertyChanged(nameof(HasNode));
            OnPropertyChanged(nameof(Segment));
            NotifyLinkState();
            if (wasVisible != IsVisible)
                OnPropertyChanged(nameof(IsVisible));
        }

        private void CloseCanvasNetworkWhenDeselected() {
            if (HasNetwork && !OpenedFromList && Selection.Count == 0 && Links.Count == 0)
                CloseNetworkSilently();
        }

        private void CloseNetworkSilently() {
            if (!HasNetwork)
                return;
            OpenedNetwork = null;
            OpenedFromList = false;
            OnPropertyChanged(nameof(OpenedNetwork));
            OnPropertyChanged(nameof(OpenedFromList));
            OnPropertyChanged(nameof(HasNetwork));
        }

        private void NotifyLinkState() {
            OnPropertyChanged(nameof(Links));
            OnPropertyChanged(nameof(Link));
            OnPropertyChanged(nameof(HasLink));
            OnPropertyChanged(nameof(HasSegment));
            OnPropertyChanged(nameof(ShowsSeveralLinks));
            OnPropertyChanged(nameof(SeveralLinksText));
            OnPropertyChanged(nameof(ShowsNetworksList));
        }
    }
}
