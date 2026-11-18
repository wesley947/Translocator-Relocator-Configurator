using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace TranslocatorRelocator.src.gui
{
    internal static class NetworkRenameDialogLayout
    {
        public const double Width = 312;
        public const double FirstRow = 24;
        public const double ButtonHeight = 28;
        private const double NameColumn = 120;
        private const double ButtonGap = 10;

        public static GuiComposer Begin(ICoreClientAPI api, string key, string title, double buttonY)
        {
            double padding = GuiStyle.ElementToDialogPadding;
            double outerWidth = Width + 2 * padding;
            double headerHeight = GuiStyle.TitleBarHeight;
            ElementBounds background = ElementBounds.FixedSize(Width, buttonY + ButtonHeight)
                .WithFixedPadding(padding);

            // The stock title bar restores saved positions and lets players move the window.
            return api.Gui.CreateCompo(key, ConfiguratorFrame.Centered(background))
                .AddShadedDialogBG(background, withTitleBar: false)
                .AddStaticCustomDraw(ElementBounds.Fixed(3, 3, outerWidth - 6, headerHeight - 3),
                    (ctx, _, bounds) =>
                    {
                        ctx.Rectangle(bounds.drawX, bounds.drawY, bounds.InnerWidth, bounds.InnerHeight);
                        ctx.SetSourceRGBA(GuiStyle.DialogStrongBgColor);
                        ctx.Fill();
                    })
                .AddStaticText(title, CairoFont.WhiteSmallText(),
                    ElementBounds.Fixed(padding, 5, Width - 16, headerHeight - 5))
                .BeginChildElements(background);
        }

        public static double NameRowHeight(string name, CairoFont nameFont)
        {
            return Math.Max(20, TextHeight(name, nameFont, Width - NameColumn));
        }

        public static double TextHeight(string text, CairoFont font, double width)
        {
            return Math.Ceiling(new TextDrawUtil().GetMultilineTextHeight(font, text, GuiElement.scaled(width))
                / GuiElement.scaled(1));
        }

        public static GuiComposer AddNameRow(GuiComposer composer, string label, string name, CairoFont nameFont,
            double y, double height)
        {
            return composer
                .AddStaticText(label, CairoFont.WhiteDetailText(), ElementBounds.Fixed(0, y, NameColumn - 8, height))
                .AddStaticText(name, nameFont, ElementBounds.Fixed(NameColumn, y, Width - NameColumn, height));
        }

        public static GuiComposer Finish(GuiComposer composer, double buttonY, string action, ActionConsumable cancel,
            ActionConsumable confirm)
        {
            double buttonWidth = (Width - ButtonGap) / 2;
            double closeX = Width + 2 * GuiStyle.ElementToDialogPadding - 32;
            return composer
                .AddSmallButton("Cancel", cancel, ElementBounds.Fixed(0, buttonY, buttonWidth, ButtonHeight), key: "cancel")
                .AddSmallButton(action, confirm,
                    ElementBounds.Fixed(buttonWidth + ButtonGap, buttonY, buttonWidth, ButtonHeight), key: "confirm")
                .EndChildElements()
                .AddButton("×", cancel, ElementBounds.Fixed(closeX, 3, 26, 24),
                    CairoFont.SmallButtonText(EnumButtonStyle.None).WithFontSize(20), EnumButtonStyle.None, "close")
                .Compose();
        }
    }
}
