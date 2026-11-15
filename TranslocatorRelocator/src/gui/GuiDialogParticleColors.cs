using System;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using TranslocatorRelocator.src.config;

namespace TranslocatorRelocator.src.gui
{
    // Client-side appearance editor; no network packets or world changes.
    public class GuiDialogParticleColors : GuiDialogGeneric
    {
        // Nine distinct, saturated colors ordered from warm to cool, then pink and white.
        // Existing custom values outside this palette are preserved until changed.
        private static readonly string[] PaletteHex =
        {
            ParticleVisualConfig.DefaultGoHome, "#FF8A00", "#FFE000",
            ParticleVisualConfig.DefaultNormal, "#00C8C8", "#0055FF",
            ParticleVisualConfig.DefaultHome, "#FF36B8", "#FFFFFF"
        };

        private static readonly int[] PaletteColors = BuildPickerColors();
        private static readonly string[] ModeLabels = { "Random", "Go Home", "Home Base" };
        private const int ModeColumnWidth = 115;
        private const int ModeColumnSpacing = ModeColumnWidth + 10;
        private const int ModeBarHeight = 16;

        private readonly ParticleVisualConfig settings;
        private int selectedMode;

        public GuiDialogParticleColors(ICoreClientAPI capi, int initialMode) : base("Translocator Particle Effects", capi)
        {
            settings = Core.ParticleVisuals ?? new ParticleVisualConfig();
            settings.Sanitize();
            selectedMode = Math.Clamp(initialMode, 0, 2);

            ElementBounds shade = ElementBounds.FixedSize(370, 372)
                .WithFixedPadding(GuiStyle.ElementToDialogPadding);
            ElementBounds root = ElementStdBounds.AutosizedMainDialog
                .WithAlignment(EnumDialogArea.RightMiddle)
                .WithFixedAlignmentOffset(-GuiStyle.DialogToScreenPadding, 0);

            var modeButtonBounds = new ElementBounds[ModeLabels.Length];
            for (int i = 0; i < modeButtonBounds.Length; i++)
            {
                modeButtonBounds[i] = ElementBounds.Fixed(i * ModeColumnSpacing, 84, ModeColumnWidth, 28);
            }

            SingleComposer = capi.Gui.CreateCompo("translocatorparticleeffects", root)
                .AddShadedDialogBG(shade)
                .AddDialogTitleBar("Translocator Particle Effects", OnTitleBarClose)
                .BeginChildElements(shade)
                .AddStaticText("Select particle type", CairoFont.WhiteSmallText(),
                    ElementBounds.Fixed(0, 37, 195, 24))
                .AddDynamicCustomDraw(ElementBounds.Fixed(0, 61, 366, ModeBarHeight + 2),
                    DrawModeBars, "modeBars")
                .AddTextToggleButtons(ModeLabels, CairoFont.WhiteSmallText(),
                    OnModeSelected, modeButtonBounds, "particleMode")

                .AddStaticText("Choose color", CairoFont.WhiteSmallText(),
                    ElementBounds.Fixed(0, 126, 195, 24))
                .AddColorListPicker(PaletteColors, OnColorPicked,
                    ElementBounds.Fixed(0, 150, 34, 28), 345, "colorPalette")
                .AddStaticText("Brightness", CairoFont.WhiteSmallText(),
                    ElementBounds.Fixed(0, 191, 170, 24))
                .AddDynamicText("", CairoFont.WhiteSmallText(),
                    ElementBounds.Fixed(312, 191, 54, 24), "brightnessValue")
                .AddSlider(OnBrightnessChanged,
                    ElementBounds.Fixed(0, 218, 366, 28), "brightness")
                .AddStaticText("Particle flow", CairoFont.WhiteSmallText(),
                    ElementBounds.Fixed(0, 254, 170, 24))
                .AddDynamicText("", CairoFont.WhiteSmallText(),
                    ElementBounds.Fixed(312, 254, 54, 24), "flowValue")
                .AddSlider(OnFlowChanged,
                    ElementBounds.Fixed(0, 281, 366, 28), "flow")
                .AddSmallButton("Use Defaults", OnResetDefaults,
                    ElementBounds.Fixed(0, 330, 145, 28))
                .AddSmallButton("Done", OnDone,
                    ElementBounds.Fixed(281, 330, 84, 28))
                .EndChildElements()
                .Compose();

            SingleComposer.GetSlider("brightness").SetValues(settings.GetBrightness(selectedMode), 30, 100, 5, "%");
            SingleComposer.GetSlider("flow").SetValues(settings.ParticleFlow, 60, 140, 5, "%");
            SingleComposer.ToggleButtonsSetValue("particleMode", selectedMode);
            RefreshDisplay();
        }

        private static int[] BuildPickerColors()
        {
            var colors = new int[PaletteHex.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                int[] rgb = ParticleVisualConfig.ParseRgb(PaletteHex[i]);
                // ColorListPicker uses ARGB, unlike the particle emission RGBA packing.
                colors[i] = ColorUtil.ToRgba(255, rgb[0], rgb[1], rgb[2]);
            }
            return colors;
        }

        private void DrawModeBars(Context ctx, ImageSurface surface, ElementBounds bounds)
        {
            // Dynamic custom drawing uses texture pixels, while button bounds use GUI units.
            double guiScale = ElementBounds.scaled(1);
            ctx.Scale(guiScale, guiScale);

            const double outlineWidth = 1.5;
            for (int i = 0; i < ModeLabels.Length; i++)
            {
                double x = i * ModeColumnSpacing;
                int[] rgb = settings.ActiveRgb(i);
                ctx.SetSourceRGB(rgb[0] / 255d, rgb[1] / 255d, rgb[2] / 255d);
                ctx.Rectangle(x, 0, ModeColumnWidth, ModeBarHeight);
                ctx.Fill();

                if (selectedMode == i)
                {
                    ctx.SetSourceRGB(1, 1, 1);
                    ctx.LineWidth = outlineWidth;
                    ctx.Rectangle(x + outlineWidth / 2, outlineWidth / 2,
                        ModeColumnWidth - outlineWidth, ModeBarHeight - outlineWidth);
                    ctx.Stroke();
                }
            }
        }

        private void RefreshDisplay()
        {
            if (SingleComposer == null) return;
            SingleComposer.GetSlider("brightness").SetValue(settings.GetBrightness(selectedMode));
            SingleComposer.GetSlider("flow").SetValue(settings.EffectiveFlow);

            SingleComposer.ToggleButtonsSetValue("particleMode", selectedMode);
            SingleComposer.GetDynamicText("brightnessValue").SetNewText(
                settings.GetBrightness(selectedMode) + "%", forceRedraw: true);
            SingleComposer.GetDynamicText("flowValue").SetNewText(
                settings.EffectiveFlow + "%", forceRedraw: true);

            string match = settings.GetColor(selectedMode);
            int selectedIndex = Array.FindIndex(PaletteHex,
                hex => string.Equals(hex, match, StringComparison.OrdinalIgnoreCase));
            SingleComposer.ColorListPickerSetValue("colorPalette", selectedIndex);
            SingleComposer.GetCustomDraw("modeBars")?.Redraw();
        }

        private void OnModeSelected(int mode)
        {
            selectedMode = mode;
            // SetValues also redraws the slider track/label when changing particle mode.
            SingleComposer.GetSlider("brightness").SetValues(settings.GetBrightness(selectedMode), 30, 100, 5, "%");
            RefreshDisplay();
        }

        private void OnColorPicked(int index)
        {
            if (index < 0 || index >= PaletteHex.Length) return;
            settings.SetCustomColor(selectedMode, PaletteHex[index]);
            RefreshDisplay();
            Core.SaveParticleVisuals();
        }

        private bool OnResetDefaults()
        {
            // An explicit reset changes stored values; controls stay editable afterward.
            settings.ResetToDefaults();
            SingleComposer.GetSlider("brightness").SetValues(settings.GetBrightness(selectedMode), 30, 100, 5, "%");
            SingleComposer.GetSlider("flow").SetValues(settings.ParticleFlow, 60, 140, 5, "%");
            RefreshDisplay();
            Core.SaveParticleVisuals();
            return true;
        }

        private bool OnBrightnessChanged(int newValue)
        {
            settings.SetBrightness(selectedMode, newValue);
            RefreshDisplay();
            return true;
        }

        private bool OnFlowChanged(int newValue)
        {
            settings.ParticleFlow = Math.Clamp(newValue, 60, 140);
            RefreshDisplay();
            return true;
        }

        private void OnTitleBarClose() => TryClose();
        private bool OnDone() { TryClose(); return true; }

        public override void OnMouseUp(MouseEvent args)
        {
            base.OnMouseUp(args);
            Core.SaveParticleVisuals();
        }

        public override void OnGuiClosed()
        {
            Core.SaveParticleVisuals();
            base.OnGuiClosed();
        }
    }
}
