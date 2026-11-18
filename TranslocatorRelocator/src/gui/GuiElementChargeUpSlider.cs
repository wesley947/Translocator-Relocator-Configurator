using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace TranslocatorRelocator.src.gui
{
    internal sealed class GuiElementChargeUpSlider : GuiElementSlider
    {
        public GuiElementChargeUpSlider(ICoreClientAPI api, ActionConsumable<int> onChanged, ElementBounds bounds)
            : base(api, onChanged, bounds)
        {
        }

        public override void OnMouseDownOnElement(ICoreClientAPI api, MouseEvent args)
        {
            if (args.Button != EnumMouseButton.Left) return;

            // Match the position and visible width of the native slider handle in Vintage Story 1.22.7.
            double handleWidth = scaled(15) * Scale;
            double trackWidth = Bounds.InnerWidth - scaled(8) * Scale - handleWidth / 2;
            double fraction = (GetValue() - TranslocatorChargeUp.Minimum)
                / (double)(TranslocatorChargeUp.Maximum - TranslocatorChargeUp.Minimum);
            double handleLeft = Bounds.renderX + trackWidth * fraction + 1;
            double handleRight = handleLeft + handleWidth + 2;
            if (args.X < handleLeft || args.X >= handleRight) return;

            base.OnMouseDownOnElement(api, args);
        }

        // Wheel scrolling over the control cannot change this gameplay setting.
        public override void OnMouseWheel(ICoreClientAPI api, MouseWheelEventArgs args) { }
    }
}
