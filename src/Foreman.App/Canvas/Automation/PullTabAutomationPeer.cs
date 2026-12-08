using Avalonia.Automation.Provider;
using Foreman.App.Canvas.Elements;

namespace Foreman.App.Canvas.Automation {
    internal sealed class PullTabAutomationPeer : ItemTabAutomationPeer, IInvokeProvider {
        private readonly NetworkNodeElement? node;

        public PullTabAutomationPeer(CanvasAutomationPeer canvasPeer, NodeAutomationPeer nodePeer, ItemTabElement tab) : base(canvasPeer, nodePeer, tab) =>
            node = nodePeer.Node as NetworkNodeElement;

        void IInvokeProvider.Invoke() => node?.RequestPull();
    }
}
