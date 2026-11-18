using Vintagestory.API.Client;

namespace TranslocatorRelocator.src.gui
{
    internal static class ConfiguratorFrame
    {
        public static ElementBounds Centered(ElementBounds frame) =>
            ElementBounds.FixedSize(frame.fixedWidth + 2 * frame.fixedPaddingX, frame.fixedHeight + 2 * frame.fixedPaddingY)
                .WithAlignment(EnumDialogArea.CenterMiddle);
    }
}
