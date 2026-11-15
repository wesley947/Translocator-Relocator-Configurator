using HarmonyLib;
using TranslocatorRelocator.src.map;
using Vintagestory.API.Client;
using Vintagestory.GameContent;

namespace TranslocatorRelocator.src.harmony.client
{
    [HarmonyPatchCategory(Core.ClientPatchCategory)]
    [HarmonyPatch(typeof(GuiDialogWorldMap))]
    internal static class WorldMapNetworkPanelPatch
    {
        [HarmonyPrefix]
        [HarmonyPatch(nameof(GuiDialogWorldMap.OnMouseDown))]
        private static bool OnMouseDown(GuiDialogWorldMap __instance, MouseEvent args)
        {
            var panel = TranslocatorMapLayer.GetFilterPanel(__instance);
            if (args.Handled || panel == null || !panel.Bounds.PointInside(args.X, args.Y)) return true;
            __instance.SingleComposer?.UnfocusOwnElements();
            panel.OnMouseDown(args);
            args.Handled = true;
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(GuiElementMap), nameof(GuiElementMap.OnMouseWheel))]
        private static bool OnMouseWheel(GuiDialogWorldMap ___worldmapdlg, MouseWheelEventArgs args)
        {
            var panel = TranslocatorMapLayer.GetFilterPanel(___worldmapdlg);
            if (panel == null || !panel.Bounds.PointInside(panel.Api.Input.MouseX, panel.Api.Input.MouseY)) return true;
            panel.OnMouseWheel(args);
            args.SetHandled(true);
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(nameof(GuiDialogWorldMap.OnMouseUp))]
        private static bool OnMouseUp(GuiDialogWorldMap __instance, MouseEvent args)
        {
            // If the panel overlaps the map, handle its clicks before waypoint placement.
            var panel = TranslocatorMapLayer.GetFilterPanel(__instance);
            if (panel == null || !panel.Bounds.PointInside(args.X, args.Y)) return true;
            panel.OnMouseUp(args);
            __instance.SingleComposer?.OnMouseUp(args);
            args.Handled = true;
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(nameof(GuiDialogWorldMap.OnRenderGUI))]
        private static void DeferPanel(GuiDialogWorldMap __instance, out GuiComposer __state)
        {
            __state = TranslocatorMapLayer.GetFilterPanel(__instance);
            if (__state != null) __state.Enabled = false;
        }

        [HarmonyPostfix]
        [HarmonyPatch(nameof(GuiDialogWorldMap.OnRenderGUI))]
        private static void RenderPanel(float deltaTime, GuiComposer __state)
        {
            if (__state == null) return;
            __state.Enabled = true;
            var render = __state.Api.Render;
            render.GlPushMatrix();
            try
            {
                render.GlTranslate(0, 0, 24);
                __state.Render(deltaTime);
            }
            finally
            {
                render.GlPopMatrix();
            }
        }
    }
}
