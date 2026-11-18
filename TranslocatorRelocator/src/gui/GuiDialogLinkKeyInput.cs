using System;
using System.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace TranslocatorRelocator.src.gui
{
    public class GuiDialogLinkKeyInput : GuiDialogGeneric
    {
        private readonly BlockPos blockEntityPos;
        private readonly string initialLinkKey;
        private readonly bool initialIsHome;

        const int MAX_KEY_LENGHT = 16;
        private bool makeHome;
        private readonly int initialParticleMode;
        private readonly TravelSettingsSnapshot travelSettings;

        internal GuiDialogLinkKeyInput(string DialogTitle, BlockPos pos, string linkKey, bool isHome,
            string[] networkNames, int initialParticleMode, TravelSettingsSnapshot travelSettings, ICoreClientAPI capi) : base(DialogTitle, capi)
        {
            blockEntityPos = pos;
            initialLinkKey = linkKey;
            initialIsHome = isHome;
            makeHome = isHome;
            this.initialParticleMode = Math.Clamp(initialParticleMode, 0, 2);
            this.travelSettings = travelSettings ?? new TravelSettingsSnapshot { Network = linkKey, IsHome = isHome };
            // First choice is only a label. Choosing a real network copies its name
            // into the original editable field; players can still type any name.
            string[] available = (networkNames ?? Array.Empty<string>())
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            string[] choices = new string[available.Length + 1];
            choices[0] = "";
            Array.Copy(available, 0, choices, 1, available.Length);
            string[] displayNames = (string[])choices.Clone();
            displayNames[0] = "Networks...";
            ElementBounds textInputBounds = ElementBounds.Fixed(0.0, 0.0, (MAX_KEY_LENGHT*10)+26, 28);
            ElementBounds clipBounds1 = textInputBounds.ForkBoundingParent().WithFixedPosition(0.0, 30.0);
            const double width = 334;
            ElementBounds shadeElementBounds = ElementBounds.FixedSize(width, 132)
                .WithFixedPadding(GuiStyle.ElementToDialogPadding);
            ElementBounds mainBounds = ConfiguratorFrame.Centered(shadeElementBounds);
            CairoFont cairoFont = CairoFont.TextInput().WithFontSize(20).WithFont("Consolas");
            cairoFont.LineHeightMultiplier = 0.9;
            var composer = capi.Gui.CreateCompo("blockentitytexteditordialog", mainBounds)
                .AddShadedDialogBG(shadeElementBounds)
                .AddDialogTitleBar(DialogTitle, OnTitleBarClose)
                .BeginChildElements(shadeElementBounds)
                .BeginClip(clipBounds1)
                .AddTextInput(textInputBounds, OnTextInputChanged, cairoFont, "linkKey")
                .EndClip()
                .AddDropDown(choices, displayNames, 0, OnNetworkChosen, ElementBounds.Fixed(199, 30, 135, 28), "existingNetworks");
            if (isHome && !string.IsNullOrEmpty(linkKey))
                composer.AddSmallButton("Rename Network…", () => OnRenameNetwork(linkKey),
                    ElementBounds.Fixed(174, 69, 160, 27), key: "renameNetwork");

            base.SingleComposer = composer
                .AddSmallButton("Network Options…", OnNetworkOptions, ElementBounds.Fixed(0, 69, 162, 27), key: "networkOptions")
                .AddStaticText("Set as Base", CairoFont.WhiteSmallText(), ElementBounds.Fixed(104, 108, 103, 24))
                .AddSwitch(value => makeHome = value, ElementBounds.Fixed(203, 100, 32, 32), "makeHome")
                .AddSmallButton(Lang.Get("Cancel"), OnButtonCancel, ElementBounds.Fixed(0, 102, 78, 28), key: "cancel")
                .AddSmallButton(Lang.Get("Save"), OnButtonSave, ElementBounds.Fixed(width - 78, 102, 78, 28), key: "save")
                .EndChildElements()
                .Compose();
            base.SingleComposer.GetTextInput("linkKey").SetMaxHeight(100);
            base.SingleComposer.GetTextInput("linkKey").SetMaxLines(1);
            base.SingleComposer.GetSwitch("makeHome").SetValue(isHome);

            if (linkKey.Length > 0)
            {
                base.SingleComposer.GetTextInput("linkKey").SetValue(linkKey);
            }
        }

        private void OnTitleBarClose()
        {
            OnButtonCancel();
        }

        private void OnNetworkChosen(string networkName, bool selected)
        {
            if (!selected || string.IsNullOrEmpty(networkName) || SingleComposer == null) return;
            SingleComposer.GetTextInput("linkKey")?.SetValue(networkName);
        }

        private void OnTextInputChanged(string value)
        {
            if (value.Length > MAX_KEY_LENGHT)
            {
                base.SingleComposer.GetTextInput("linkKey").SetValue(value.Remove(MAX_KEY_LENGHT));
            }
        }

        private bool OnButtonSave()
        {
            string enteredKey = SingleComposer.GetTextInput("linkKey").GetText();
            string newKey = enteredKey.Trim();
            bool keyChanged = enteredKey != initialLinkKey && newKey != initialLinkKey;
            if (keyChanged || makeHome != initialIsHome) OnSave(newKey);
            TryClose();
            return true;
        }

        private bool OnNetworkOptions()
        {
            TryClose();
            new GuiDialogNetworkOptions(blockEntityPos, travelSettings, capi, initialParticleMode).TryOpen();
            return true;
        }

        private bool OnRenameNetwork(string currentNetwork)
        {
            TryClose();
            new GuiDialogNetworkRenameInput(blockEntityPos, currentNetwork, capi).TryOpen();
            return true;
        }

        private bool OnButtonCancel()
        {
            TryClose();
            return true;
        }

        public override bool OnEscapePressed() => OnButtonSave();

        public override void OnKeyDown(KeyEvent args)
        {
            if (args.KeyCode == ((int)GlKeys.Enter) && base.SingleComposer.GetTextInput("linkKey").HasFocus)
            {
                OnButtonSave();
                return;
            }
            base.OnKeyDown(args);
        }

        private void OnSave(string linkKey)
        {
            byte[] data = SerializerUtil.Serialize(new EditLinkKeyPacket
            {
                LinkKey = linkKey,
                IsHome = makeHome
            });
            capi.Network.SendBlockEntityPacket(blockEntityPos, 1002, data);
        }
    }
}
