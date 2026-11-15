using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace TranslocatorRelocator.src.gui
{
    public class GuiDialogNetworkRenameInput : GuiDialogGeneric
    {
        private readonly BlockPos blockPos;
        private readonly string oldKey;

        public GuiDialogNetworkRenameInput(BlockPos pos, string oldNetwork, ICoreClientAPI api)
            : base("Rename Entire Network", api)
        {
            blockPos = pos;
            oldKey = oldNetwork;
            const double width = NetworkRenameDialogLayout.Width;
            const double currentNameY = NetworkRenameDialogLayout.FirstRow;
            var nameFont = CairoFont.WhiteSmallText().WithWeight(Cairo.FontWeight.Bold);
            double currentNameHeight = NetworkRenameDialogLayout.NameRowHeight(oldKey, nameFont);
            double labelY = currentNameY + currentNameHeight + 8;
            var labelFont = CairoFont.WhiteDetailText();
            double inputY = labelY + NetworkRenameDialogLayout.TextHeight("New name", labelFont, width) + 4;
            const double inputHeight = 28;
            double buttonY = inputY + inputHeight + 12;

            var composer = NetworkRenameDialogLayout.Begin(api, "networkRenameInput", DialogTitle, buttonY);
            NetworkRenameDialogLayout.AddNameRow(composer, "Current name", oldKey, nameFont, currentNameY, currentNameHeight)
                .AddStaticText("New name", labelFont, ElementBounds.Fixed(0, labelY, width, inputY - labelY))
                .AddTextInput(ElementBounds.Fixed(0, inputY, width, inputHeight), OnNameChanged,
                    CairoFont.TextInput().WithFontSize(16), "newNetwork");
            SingleComposer = NetworkRenameDialogLayout.Finish(composer, buttonY, "Review Rename", OnCancel, OnReview);
            SingleComposer.GetTextInput("newNetwork").SetMaxLines(1);
            SingleComposer.GetTextInput("newNetwork").SetValue(oldNetwork);
        }

        private void OnNameChanged(string value)
        {
            if (value.Length > 16) SingleComposer.GetTextInput("newNetwork").SetValue(value.Substring(0, 16));
        }
        private bool OnCancel() { TryClose(); return true; }
        private bool OnReview()
        {
            string newName = SingleComposer.GetTextInput("newNetwork").GetText().Trim();
            if (newName.Length == 0 || newName == oldKey) return true;
            capi.Network.SendBlockEntityPacket(blockPos, 1004, SerializerUtil.Serialize(new NetworkRenamePacket
            {
                OldKey = oldKey, NewKey = newName
            }));
            TryClose();
            return true;
        }
    }
}
