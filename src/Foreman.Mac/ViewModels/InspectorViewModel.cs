using CommunityToolkit.Mvvm.ComponentModel;
using Foreman.Graph;
using System.Collections.Generic;

namespace Foreman.Mac.ViewModels {
    public enum InspectorSegment { Recipe, Flow, Link }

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
        public bool HasSegment => HasNode || HasLink;
        public bool ShowsSeveralLinks => Selection.Count == 0 && Links.Count > 1;
        public string SeveralLinksText => $"{Links.Count} links selected";
        public bool ShowsEmpty => !HasSegment && !ShowsSeveralLinks;
        public InspectorSegment Segment => HasLink ? InspectorSegment.Link : Node is IRecipeNodeViewModel ? InspectorSegment.Recipe : InspectorSegment.Flow;
        public bool IsVisible => IsPinned || ShowOverride || Selection.Count > 0 || Links.Count > 0;

        public void SetSelection(IReadOnlyList<INodeViewModel> nodes) {
            bool wasVisible = IsVisible;
            Selection = nodes;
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
            Links = links;
            OnPropertyChanged(nameof(Node));
            OnPropertyChanged(nameof(HasNode));
            OnPropertyChanged(nameof(Segment));
            NotifyLinkState();
            if (wasVisible != IsVisible)
                OnPropertyChanged(nameof(IsVisible));
        }

        private void NotifyLinkState() {
            OnPropertyChanged(nameof(Links));
            OnPropertyChanged(nameof(Link));
            OnPropertyChanged(nameof(HasLink));
            OnPropertyChanged(nameof(HasSegment));
            OnPropertyChanged(nameof(ShowsSeveralLinks));
            OnPropertyChanged(nameof(SeveralLinksText));
            OnPropertyChanged(nameof(ShowsEmpty));
        }
    }
}
