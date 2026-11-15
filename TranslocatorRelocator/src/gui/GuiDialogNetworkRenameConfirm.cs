using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace TranslocatorRelocator.src.gui
{
    public class GuiDialogNetworkRenameConfirm : GuiDialogGeneric
    {
        private readonly BlockPos blockPos;
        private readonly NetworkRenamePacket rename;

        public GuiDialogNetworkRenameConfirm(BlockPos pos, NetworkRenamePacket details, ICoreClientAPI api)
            : base("Confirm Network Rename", api)
        {
            blockPos = pos;
            rename = details;
            const double width = NetworkRenameDialogLayout.Width;
            const double currentNameY = NetworkRenameDialogLayout.FirstRow;
            var nameFont = CairoFont.WhiteSmallText().WithWeight(Cairo.FontWeight.Bold);
            double currentNameHeight = NetworkRenameDialogLayout.NameRowHeight(rename.OldKey, nameFont);
            double newNameHeight = NetworkRenameDialogLayout.NameRowHeight(rename.NewKey, nameFont);
            double newNameY = currentNameY + currentNameHeight + 4;
            double summaryY = newNameY + newNameHeight + 8;
            string unit = rename.ExpectedCount == 1 ? "translocator" : "translocators";
            string summary = $"Updates {rename.ExpectedCount} {unit}, including any in unloaded areas.";
            var summaryFont = CairoFont.WhiteDetailText();
            double summaryHeight = NetworkRenameDialogLayout.TextHeight(summary, summaryFont, width);
            double buttonY = summaryY + summaryHeight + 12;

            var composer = NetworkRenameDialogLayout.Begin(api, "networkRenameConfirm", DialogTitle, buttonY);
            NetworkRenameDialogLayout.AddNameRow(composer, "Current name", rename.OldKey, nameFont, currentNameY, currentNameHeight);
            NetworkRenameDialogLayout.AddNameRow(composer, "New name", rename.NewKey, nameFont, newNameY, newNameHeight)
                .AddStaticText(summary, summaryFont, ElementBounds.Fixed(0, summaryY, width, summaryHeight));
            SingleComposer = NetworkRenameDialogLayout.Finish(composer, buttonY, "Rename All", OnCancel, OnConfirm);
        }
        private bool OnCancel() { TryClose(); return true; }
        private bool OnConfirm()
        {
            capi.Network.SendBlockEntityPacket(blockPos, 1006, SerializerUtil.Serialize(rename));
            TryClose();
            return true;
        }
    }
}
