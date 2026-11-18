using System;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using TranslocatorRelocator.src.config;

namespace TranslocatorRelocator.src.gui
{
    internal sealed partial class GuiDialogNetworkOptions
    {
        private static readonly string[] PaletteHex =
        {
            ParticleVisualConfig.DefaultGoHome, "#FF8A00", "#FFE000",
            ParticleVisualConfig.DefaultNormal, "#00C8C8", "#0055FF",
            ParticleVisualConfig.DefaultHome, "#FF36B8", "#FFFFFF"
        };

        private static readonly int[] PaletteColors = Array.ConvertAll(PaletteHex, hex =>
        {
            int[] rgb = ParticleVisualConfig.ParseRgb(hex);
            return ColorUtil.ToRgba(255, rgb[0], rgb[1], rgb[2]);
        });

        private static readonly string[] ModeLabels = { "Random", "Go Home", "Home Base" };
        private readonly ParticleVisualConfig particles;
        private int selectedMode;

        private void AddParticleControls(GuiComposer composer)
        {
            ElementBounds[] modes = [ElementBounds.Fixed(0, 83, 115, 27), ElementBounds.Fixed(125, 83, 115, 27), ElementBounds.Fixed(250, 83, 115, 27)];
            composer.AddStaticText("Particle Colors", CairoFont.WhiteSmallText(), ElementBounds.Fixed(0, 60, 160, 22))
                .AddStaticText("Applies only to you", RightText(), ElementBounds.Fixed(180, 61, 190, 22))
                .AddTextToggleButtons(ModeLabels, CairoFont.WhiteSmallText(), OnModeSelected, modes, "particleMode");

            for (int i = 0; i < PaletteColors.Length; i++)
            {
                int index = i;
                var swatch = new ParticleSwatch(capi, PaletteColors[i], ElementBounds.Fixed(i * 41, 119, 36, 26));
                swatch.handler = _ => OnColorPicked(index);
                composer.AddInteractiveElement(swatch, "colorPalette-" + index);
            }

            composer.AddStaticText("Brightness", CairoFont.WhiteSmallText(), ElementBounds.Fixed(0, 156, 140, 22))
                .AddSmallButton("Default", ResetModeBrightness, ElementBounds.Fixed(240, 153, 73, 24), key: "brightnessDefault")
                .AddDynamicText("", RightText(), ElementBounds.Fixed(317, 157, 53, 22), "brightnessValue")
                .AddSlider(OnBrightnessChanged, ElementBounds.Fixed(0, 179, ContentWidth, 26), "brightness")
                .AddStaticCustomDraw(ElementBounds.Fixed(0, 205, ContentWidth, 5), DrawBrightnessTick)
                .AddStaticText("Particle flow", CairoFont.WhiteSmallText(), ElementBounds.Fixed(0, 213, 170, 22))
                .AddDynamicText("", RightText(), ElementBounds.Fixed(317, 214, 53, 22), "flowValue")
                .AddSlider(OnFlowChanged, ElementBounds.Fixed(0, 236, ContentWidth, 26), "flow")
                .AddSmallButton("Use Defaults", OnResetDefaults, ElementBounds.Fixed(0, FooterY, 136, 28), key: "particleDefaults");

            var edit = PendingTravelEdit();
            if (edit.HasDefaultsEdit || edit.HasPadEdit)
                composer.AddSmallButton("Cancel Travel", () => TryClose(), ElementBounds.Fixed(155, FooterY, 106, 28), key: "cancel");
            composer.AddSmallButton(edit.HasDefaultsEdit || edit.HasPadEdit ? "Save Travel" : "Done",
                OnSave, ElementBounds.Fixed(270, FooterY, 100, 28), key: "save");
        }

        private static void DrawBrightnessTick(Context context, ImageSurface surface, ElementBounds bounds)
        {
            // Match the native slider's handle center at the 60% palette color.
            double x = bounds.drawX + GuiElement.scaled(8.5)
                + (bounds.InnerWidth - GuiElement.scaled(15.5)) * (ParticleVisualConfig.DefaultBrightness - 30) / 70;
            context.SetSourceRGBA(1, 1, 1, .65);
            context.Rectangle(x, bounds.drawY, GuiElement.scaled(1), bounds.InnerHeight);
            context.Fill();
        }

        private void InitializeParticleControls()
        {
            SetBrightnessSlider();
            SingleComposer.GetSlider("flow").SetValues(particles.EffectiveFlow, 60, 140, 5, "%");
            RefreshParticles();
        }

        private void SetBrightnessSlider() => SingleComposer.GetSlider("brightness")
            .SetValues(particles.GetBrightness(selectedMode), 30, 100, 5, "%");

        private void RefreshParticles()
        {
            SingleComposer.ToggleButtonsSetValue("particleMode", selectedMode);
            SingleComposer.GetDynamicText("brightnessValue").SetNewText(particles.GetBrightness(selectedMode) + "%");
            SingleComposer.GetDynamicText("flowValue").SetNewText(particles.EffectiveFlow + "%");

            string current = particles.GetColor(selectedMode);
            int selected = Array.IndexOf(PaletteHex, current);
            for (int i = 0; i < PaletteHex.Length; i++)
            {
                var swatch = (ParticleSwatch)SingleComposer.GetElement("colorPalette-" + i);
                swatch.SetValue(i == selected);
                if (i == selected) swatch.SetPreview(particles.ActiveRgb(selectedMode));
            }
        }

        private void OnModeSelected(int mode)
        {
            selectedMode = mode;
            SetBrightnessSlider();
            RefreshParticles();
        }

        private void OnColorPicked(int index)
        {
            particles.SetCustomColor(selectedMode, PaletteHex[index]);
            RefreshParticles();
            Core.SaveParticleVisuals();
        }

        private bool ResetModeBrightness()
        {
            particles.SetBrightness(selectedMode, ParticleVisualConfig.DefaultBrightness);
            SetBrightnessSlider();
            RefreshParticles();
            Core.SaveParticleVisuals();
            return true;
        }

        private bool OnResetDefaults()
        {
            particles.ResetToDefaults();
            InitializeParticleControls();
            Core.SaveParticleVisuals();
            return true;
        }

        private bool OnBrightnessChanged(int level)
        {
            particles.SetBrightness(selectedMode, level);
            RefreshParticles();
            return true;
        }

        private bool OnFlowChanged(int level)
        {
            particles.ParticleFlow = level;
            RefreshParticles();
            return true;
        }

        private sealed class ParticleSwatch : GuiElementColorListPicker
        {
            private LoadedTexture preview;
            private int? previewColor;

            public ParticleSwatch(ICoreClientAPI api, int color, ElementBounds bounds) : base(api, color, bounds)
            {
                preview = new LoadedTexture(api);
            }

            public void SetPreview(int[] rgb)
            {
                int color = ColorUtil.ToRgba(255, rgb[0], rgb[1], rgb[2]);
                if (previewColor == color && preview.Width == Bounds.OuterWidthInt && preview.Height == Bounds.OuterHeightInt) return;

                using var surface = new ImageSurface(Format.Argb32, Bounds.OuterWidthInt, Bounds.OuterHeightInt);
                using var context = new Context(surface);
                context.SetSourceRGB(rgb[0] / 255d, rgb[1] / 255d, rgb[2] / 255d);
                context.Paint();
                generateTexture(surface, ref preview);
                previewColor = color;
            }

            public override void RenderInteractiveElements(float deltaTime)
            {
                if (On && previewColor.HasValue)
                    api.Render.Render2DTexturePremultipliedAlpha(preview.TextureId, Bounds);
                base.RenderInteractiveElements(deltaTime);
            }

            public override void Dispose()
            {
                preview.Dispose();
                base.Dispose();
            }
        }
    }
}
