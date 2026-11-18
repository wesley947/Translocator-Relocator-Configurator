using System;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace TranslocatorRelocator.src.gui
{
    internal sealed partial class GuiDialogNetworkOptions
    {
        private static readonly string[] NetworkLandingOptions = { "Front", "Pad" };
        private readonly TravelSettingsSnapshot initial;
        private readonly BlockPos position;
        private int networkCharge;
        private TravelLanding networkLanding;
        private bool overrideTime;
        private bool hasCustomChargeDraft;
        private int padCharge;
        private TravelLanding padLanding;

        private void AddTravelControls(GuiComposer composer)
        {
            bool hasNetwork = !string.IsNullOrEmpty(initial.Network);

            if (initial.CanEditNetwork)
            {
                composer.AddStaticText("Network defaults", CairoFont.WhiteSmallText(), ElementBounds.Fixed(0, 63, ContentWidth, 21))
                    .AddStaticText("Default wait before travel", CairoFont.WhiteDetailText(), EnumTextOrientation.Center,
                        ElementBounds.Fixed(0, 91, ContentWidth, 20), "networkWaitLabel")
                    .AddDynamicText("", RightText(), ElementBounds.Fixed(234, 91, 136, 20), "networkReadout");
                AddChargeSlider(composer, "network", 114, OnNetworkCharge);
                string landingLabel = initial.IsHome ? "Arrival at other pads" : "Default arrival";
                composer.AddStaticText(landingLabel, CairoFont.WhiteDetailText(), ElementBounds.Fixed(0, 156, 216, 21))
                    .AddDropDown(NetworkLandingOptions, NetworkLandingOptions, Array.IndexOf(NetworkLandingOptions, networkLanding.ToString()),
                        OnNetworkLanding, ElementBounds.Fixed(220, 151, 150, 25), "networkLanding");
                AddTravelDivider(composer, 184);
            }

            if (initial.IsHome)
            {
                composer.AddStaticText("This Home Base", CairoFont.WhiteSmallText(),
                        ElementBounds.Fixed(0, 195, 155, 20), "homeBaseHeading")
                    .AddStaticText("You always arrive in front", RightText(),
                        ElementBounds.Fixed(158, 196, 212, 20), "fixedArrival");
                AddLocalWaitRow(composer, 222);
            }
            else
            {
                double localY = initial.CanEditNetwork ? 190 : 68;
                string[] codes = ["Inherit", .. NetworkLandingOptions];
                string[] labels = [hasNetwork ? "Use Network Default" : "Use Mod Default", .. NetworkLandingOptions];
                composer.AddStaticText("When you arrive here", CairoFont.WhiteSmallText(), ElementBounds.Fixed(0, localY + 5, 179, 21))
                    .AddDropDown(codes, labels, Array.IndexOf(codes, padLanding.ToString()), OnPadLanding,
                        ElementBounds.Fixed(181, localY, 189, 26), "padLanding")
                    .AddDynamicText("", CairoFont.WhiteDetailText(), ElementBounds.Fixed(0, localY + 29, ContentWidth, 20), "effectiveArrival");
                if (!initial.CanEditNetwork)
                {
                    composer.AddStaticText("When you leave from here", CairoFont.WhiteSmallText(),
                            ElementBounds.Fixed(0, 138, ContentWidth, 21))
                        .AddStaticText("Choose Pad to land on the translocator. If you stay on it, it can start another trip. Choose Front to land in front of it.",
                            CairoFont.WhiteDetailText(), ElementBounds.Fixed(0, 225, ContentWidth, 54), "arrivalHelp");
                }
                AddLocalWaitRow(composer, initial.CanEditNetwork ? 240 : 166);
            }

            composer.AddSmallButton("Cancel", () => TryClose(), ElementBounds.Fixed(166, FooterY, 92, 28), key: "cancel")
                .AddSmallButton("Save", OnSave, ElementBounds.Fixed(278, FooterY, 92, 28), key: "save");
        }

        private void AddLocalWaitRow(GuiComposer composer, double y)
        {
            composer.AddSwitch(OnOverrideTime, ElementBounds.Fixed(0, y, 20, 20), "overrideTime", size: 20)
                .AddStaticText("Use a different wait time", CairoFont.WhiteDetailText(), ElementBounds.Fixed(27, y + 2, 171, 20))
                .AddDynamicText("", RightText(), ElementBounds.Fixed(201, y + 2, 169, 20), "effectiveCharge");
            if (overrideTime) AddChargeSlider(composer, "pad", y + 23, OnPadCharge, height: 21);
        }

        private static void AddTravelDivider(GuiComposer composer, double y)
        {
            composer.AddStaticCustomDraw(ElementBounds.Fixed(0, y, ContentWidth, 1), (context, _, bounds) =>
            {
                context.SetSourceRGBA(0.88, 0.78, 0.64, 0.26);
                context.Rectangle(bounds.drawX, bounds.drawY, bounds.InnerWidth, bounds.InnerHeight);
                context.Fill();
            });
        }

        private void InitializeTravelControls()
        {
            if (initial.CanEditNetwork) InitializeChargeSlider("network", networkCharge);
            if (overrideTime) InitializeChargeSlider("pad", padCharge);
            SingleComposer.GetSwitch("overrideTime").SetValue(overrideTime);
            RefreshTravel();
        }

        private static CairoFont RightText() => CairoFont.WhiteDetailText().WithOrientation(EnumTextOrientation.Right);

        private void AddChargeSlider(GuiComposer composer, string key, double y, ActionConsumable<int> onChange, int height = 25)
        {
            composer.AddInteractiveElement(
                new GuiElementChargeUpSlider(capi, onChange, ElementBounds.Fixed(0, y, ContentWidth, height)), key);
        }

        private void InitializeChargeSlider(string key, int value)
        {
            var slider = SingleComposer.GetSlider(key);
            slider.OnSliderTooltip = TranslocatorChargeUp.FormatSeconds;
            slider.SetSkipValues(TranslocatorChargeUp.SliderSkipValues());
            slider.SetValues(value, TranslocatorChargeUp.Minimum, TranslocatorChargeUp.Maximum, 1);
        }

        private void RefreshTravel()
        {
            if (initial.CanEditNetwork)
                SingleComposer.GetDynamicText("networkReadout").SetNewText(TranslocatorChargeUp.FormatSeconds(networkCharge));

            string timing = TranslocatorChargeUp.FormatSeconds(overrideTime ? padCharge : networkCharge);
            string defaultSource = string.IsNullOrEmpty(initial.Network) ? "Mod default" : "Network default";
            SingleComposer.GetDynamicText("effectiveCharge").SetNewText(overrideTime ? timing : $"{timing} · {defaultSource}");
            if (!initial.IsHome)
            {
                TravelLanding arrival = padLanding == TravelLanding.Inherit ? networkLanding : padLanding;
                SingleComposer.GetDynamicText("effectiveArrival").SetNewText(arrival == TravelLanding.Pad ? "Currently lands on the pad" : "Currently lands in front");
            }
        }

        private bool OnNetworkCharge(int value) { networkCharge = value; RefreshTravel(); return true; }
        private bool OnPadCharge(int value) { padCharge = value; hasCustomChargeDraft = true; RefreshTravel(); return true; }
        private void OnNetworkLanding(string value, bool selected)
        {
            if (selected && Enum.TryParse(value, out TravelLanding landing)) { networkLanding = landing; RefreshTravel(); }
        }

        private void OnPadLanding(string value, bool selected)
        {
            if (selected && Enum.TryParse(value, out TravelLanding landing)) { padLanding = landing; RefreshTravel(); }
        }

        private void OnOverrideTime(bool value) => RebuildAfterInput(() =>
        {
            overrideTime = value;
            if (value && !hasCustomChargeDraft) padCharge = networkCharge;
        });

        private TravelSettingsEdit PendingTravelEdit()
        {
            int localCharge = overrideTime ? padCharge : 0;
            return new TravelSettingsEdit
            {
                Network = initial.Network ?? "",
                NetworkCharge = initial.CanEditNetwork && networkCharge != initial.Defaults.ChargeUpTenths ? networkCharge : 0,
                NetworkLanding = initial.CanEditNetwork && networkLanding != initial.Defaults.Landing ? networkLanding : TravelLanding.Unchanged,
                PadCharge = localCharge == initial.PadChargeOverride ? 0 : localCharge == 0 ? -1 : localCharge,
                PadLanding = initial.IsHome || padLanding == initial.PadLandingOverride ? TravelLanding.Unchanged : padLanding
            };
        }

        private bool OnSave()
        {
            var edit = PendingTravelEdit();
            if (edit.HasDefaultsEdit || edit.HasPadEdit)
                capi.Network.SendBlockEntityPacket(position, 1007, SerializerUtil.Serialize(edit));
            TryClose();
            return true;
        }
    }
}
