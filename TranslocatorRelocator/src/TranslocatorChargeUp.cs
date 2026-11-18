using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Vintagestory.API.Common;

namespace TranslocatorRelocator.src
{
    internal static class TranslocatorChargeUp
    {
        public const int ModDefault = 30;
        public const int VanillaDefault = 44;
        public const int Minimum = 20;
        public const int Maximum = 60;
        public const string Attribute = "trfChargeUpTenths";

        public static bool IsSupported(int tenths) =>
            tenths is Minimum or 25 or ModDefault or 35 or 40 or VanillaDefault or 50 or 55 or Maximum;
        public static int Validate(int tenths) => IsSupported(tenths) ? tenths : ModDefault;
        public static float ToSeconds(int tenths) => tenths / 10f;

        // Scale the blend-in curve to the warmup while leaving the gear tracks at their vanilla playback rate.
        public static float SpinEaseIn(int tenths) => (float)VanillaDefault / tenths;
        public static string FormatSeconds(int tenths) => ToSeconds(tenths).ToString("0.0", CultureInfo.InvariantCulture) + " s";

        public static HashSet<int> SliderSkipValues() =>
            Enumerable.Range(Minimum, Maximum - Minimum + 1).Where(tenths => !IsSupported(tenths)).ToHashSet();

        public static void ExtendSpinAnimation(Shape shape)
        {
            const int extendedEndFrame = 239;
            var spin = shape?.Animations?.FirstOrDefault(animation => animation.Code == "teleport");
            // This continues the stock 180-frame clip's linear gear tracks through the longest warmup.
            if (spin?.QuantityFrames != 180 || spin.KeyFrames is not { Length: >= 2 }) return;
            var first = spin.KeyFrames[0];
            var last = spin.KeyFrames[^1];
            if (first.Frame != 0 || last.Frame != 179 || first.Elements == null || last.Elements == null) return;

            double extension = (extendedEndFrame - last.Frame) / (double)(last.Frame - first.Frame);
            var continued = new Dictionary<string, AnimationKeyFrameElement>();
            foreach (var (name, end) in last.Elements)
            {
                if (!first.Elements.TryGetValue(name, out var start) || !end.RotationSet) continue;
                continued.Add(name, new AnimationKeyFrameElement
                {
                    RotationX = end.RotationX + (end.RotationX - start.RotationX) * extension,
                    RotationY = end.RotationY + (end.RotationY - start.RotationY) * extension,
                    RotationZ = end.RotationZ + (end.RotationZ - start.RotationZ) * extension
                });
            }
            spin.KeyFrames = [.. spin.KeyFrames, new AnimationKeyFrame { Frame = extendedEndFrame, Elements = continued }];
            spin.QuantityFrames = extendedEndFrame + 1;
        }
    }
}
