using System.Globalization;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using TranslocatorRelocator.src.config;

namespace TranslocatorRelocator.src.gui
{
    internal sealed partial class GuiDialogNetworkOptions : GuiDialogGeneric
    {
        private const int ContentWidth = 370;
        private const int FooterY = 286;
        private const int TitleContextWidth = 195;
        private static readonly string[] Tabs = { "Particles", "Travel" };
        private bool showTravel;

        public GuiDialogNetworkOptions(BlockPos position, TravelSettingsSnapshot settings, ICoreClientAPI api, int initialParticleMode)
            : base("Network Options", api)
        {
            initial = settings;
            this.position = position;
            networkCharge = settings.Defaults.ChargeUpTenths;
            networkLanding = settings.Defaults.Landing;
            overrideTime = settings.PadChargeOverride != 0;
            hasCustomChargeDraft = overrideTime;
            padCharge = settings.Defaults.EffectiveCharge(settings.PadChargeOverride);
            padLanding = settings.PadLandingOverride;
            particles = Core.ParticleVisuals ?? new ParticleVisualConfig();
            particles.Sanitize();
            selectedMode = System.Math.Clamp(initialParticleMode, 0, 2);
            ComposeOptions();
        }

        private void ComposeOptions()
        {
            var previous = SingleComposer;
            var frame = ElementBounds.FixedSize(ContentWidth, FooterY + 30)
                .WithFixedPadding(GuiStyle.ElementToDialogPadding);
            ElementBounds[] tabBounds = [ElementBounds.Fixed(0, 28, 181, 26), ElementBounds.Fixed(189, 28, 181, 26)];
            var composer = capi.Gui.CreateCompo("translocatornetworkoptions", ConfiguratorFrame.Centered(frame))
                .AddShadedDialogBG(frame)
                .AddDialogTitleBar(DialogTitle, () => TryClose())
                .BeginChildElements(frame);
            var contextFont = RightText();
            composer.AddStaticText(FitTitleContext(contextFont), contextFont,
                    ElementBounds.Fixed(134, -14, TitleContextWidth, 20), "networkTitle")
                .AddTextToggleButtons(Tabs, CairoFont.WhiteSmallText(), SelectTab, tabBounds, "optionsTab");

            if (showTravel) AddTravelControls(composer);
            else AddParticleControls(composer);

            SingleComposer = composer.EndChildElements().Compose();
            previous?.Dispose();
            SingleComposer.ToggleButtonsSetValue("optionsTab", showTravel ? 1 : 0);
            if (showTravel) InitializeTravelControls();
            else InitializeParticleControls();
        }

        private string FitTitleContext(CairoFont font)
        {
            if (string.IsNullOrEmpty(initial.Network)) return "No network assigned";

            string name = initial.Network;
            string count = $" ({initial.NetworkSize})";
            double maxWidth = GuiElement.scaled(TitleContextWidth - 2);
            if (font.GetTextExtents(name + count).XAdvance <= maxWidth) return name + count;

            foreach (int end in System.Linq.Enumerable.Reverse(StringInfo.ParseCombiningCharacters(name)))
            {
                string shortened = name[..end] + "…" + count;
                if (font.GetTextExtents(shortened).XAdvance <= maxWidth) return shortened;
            }
            return count.TrimStart();
        }

        private void SelectTab(int index)
        {
            if (showTravel == (index == 1)) return;
            RebuildAfterInput(() => showTravel = index == 1);
        }

        private void RebuildAfterInput(System.Action change)
        {
            // The native controls are still dispatching input on the current composer.
            capi.Event.EnqueueMainThreadTask(() =>
            {
                if (!IsOpened()) return;
                change();
                ComposeOptions();
            }, "translocatornetworkoptions");
        }

        public override bool OnEscapePressed() => OnSave();

        public override void OnMouseUp(MouseEvent args)
        {
            base.OnMouseUp(args);
            if (!showTravel) Core.SaveParticleVisuals();
        }

        public override void OnGuiClosed()
        {
            Core.SaveParticleVisuals();
            base.OnGuiClosed();
        }
    }
}
