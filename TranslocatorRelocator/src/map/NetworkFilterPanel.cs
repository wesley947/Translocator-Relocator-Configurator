using System;
using System.Collections.Generic;
using System.Linq;
using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace TranslocatorRelocator.src.map
{
    internal sealed record NetworkFilterRow(string Name, int Count, Vec4f Color);

    internal sealed class NetworkFilterPanel
    {
        private const int PanelWidth = 246;
        private const int PanelHeight = 344;
        private readonly NetworkList list;
        private readonly GuiDialogWorldMap dialog;

        internal GuiComposer Composer { get; }
        internal bool Enabled { get => Composer.Enabled; set => Composer.Enabled = value; }

        internal NetworkFilterPanel(ICoreClientAPI capi, string key, ElementBounds mapBounds, NetworkVisibility visibility,
            GuiDialogWorldMap dialog = null)
        {
            this.dialog = dialog;
            var panelBounds = new PanelBounds(mapBounds, capi.Gui.WindowBounds);
            var scrollbar = new PanelScrollbar(capi, offset => list.ScrollTo(offset),
                ElementBounds.Fixed(226, 96, 11, 238));
            list = new NetworkList(capi, ElementBounds.Fixed(9, 96, 215, 238), visibility, scrollbar, panelBounds);

            Composer = capi.Gui.CreateCompo(key, panelBounds)
                .AddDialogBG(ElementBounds.FixedSize(PanelWidth, PanelHeight), false)
                .AddStaticText("Networks", CairoFont.WhiteSmallText(), ElementBounds.Fixed(10, 7, 226, 24))
                .AddTextInput(ElementBounds.Fixed(9, 35, 228, 24), list.Search,
                    CairoFont.TextInput().WithFontSize(14), "search")
                .AddSmallButton("Show all", () => list.SetAllVisible(true), ElementBounds.Fixed(9, 66, 108, 23))
                .AddSmallButton("Hide all", () => list.SetAllVisible(false), ElementBounds.Fixed(129, 66, 108, 23))
                .AddInset(ElementBounds.Fixed(9, 96, 215, 238), 2)
                .AddInteractiveElement(list)
                .AddInteractiveElement(scrollbar)
                .Compose(focusFirstElement: false);
            Composer.GetTextInput("search").SetPlaceHolderText("Search networks");
            Composer.Enabled = false;
            Reposition();
        }

        internal void SetNetworks(NetworkFilterRow[] rows) => list.SetNetworks(rows);

        private IEnumerable<ElementBounds> OtherPanels()
        {
            if (dialog == null) yield break;
            foreach (var (key, composer) in dialog.Composers)
            {
                if (key != "single" && composer != Composer && composer.Enabled)
                    yield return composer.Bounds;
            }
        }

        internal void Reposition()
        {
            var bounds = (PanelBounds)Composer.Bounds;
            if (bounds.UpdatePosition(OtherPanels())) bounds.CalcWorldBounds();
        }

        private sealed class PanelBounds : ElementBounds
        {
            private readonly ElementBounds map;
            private readonly ElementBounds window;

            internal PanelBounds(ElementBounds map, ElementBounds window)
            {
                this.map = map;
                this.window = window;
                ParentBounds = window;
                BothSizing = ElementSizing.Fixed;
                fixedWidth = PanelWidth;
                fixedHeight = PanelHeight;
                UpdatePosition(Array.Empty<ElementBounds>());
            }

            internal bool UpdatePosition(IEnumerable<ElementBounds> otherPanels)
            {
                double width = scaled(PanelWidth);
                double height = scaled(PanelHeight);
                double gap = scaled(8);
                double mapRight = map.renderX + map.OuterWidth;
                double minX = window.renderX + gap;
                double maxX = Math.Max(minX, window.renderX + window.InnerWidth - width - gap);
                double minY = window.renderY + gap;
                double maxY = Math.Max(minY, window.renderY + window.InnerHeight - height - gap);
                double dockX = Math.Clamp(mapRight + gap, minX, maxX);
                double topY = Math.Clamp(map.renderY, minY, maxY);
                double x = dockX;
                double y = topY;

                var occupied = otherPanels.Where(bounds => bounds.OuterWidth > 0 && bounds.OuterHeight > 0).ToArray();
                if (occupied.Any(bounds => Overlaps(bounds, dockX, topY)))
                {
                    // Prefer the right-hand dock, moving below existing panels before moving left.
                    var xs = occupied.Select(bounds => bounds.renderX - width - gap).Prepend(dockX)
                        .Where(candidate => candidate >= minX && candidate <= maxX).OrderDescending().Distinct();
                    var ys = occupied.Select(bounds => bounds.renderY + bounds.OuterHeight + gap).Prepend(topY)
                        .Append(maxY).Where(candidate => candidate >= minY && candidate <= maxY).Order().Distinct();
                    var free = (from left in xs
                                from top in ys
                                where !occupied.Any(bounds => Overlaps(bounds, left, top))
                                select (left, top)).FirstOrDefault((dockX, topY));
                    x = free.Item1;
                    y = free.Item2;
                }

                x = (x - window.renderX) / scaled(1);
                y = (y - window.renderY) / scaled(1);
                if (fixedX == x && fixedY == y &&
                    absFixedX == scaled(x) && absFixedY == scaled(y)) return false;
                fixedX = x;
                fixedY = y;
                return true;

                bool Overlaps(ElementBounds bounds, double left, double top) =>
                    left < bounds.renderX + bounds.OuterWidth + gap &&
                    left + width + gap > bounds.renderX &&
                    top < bounds.renderY + bounds.OuterHeight + gap &&
                    top + height + gap > bounds.renderY;
            }
        }

        private sealed class PanelScrollbar(ICoreClientAPI capi, Action<float> onScroll, ElementBounds bounds)
            : GuiElementScrollbar(capi, onScroll, bounds)
        {
            public override void ComposeElements(Context ctx, ImageSurface surface)
            {
                Bounds.CalcWorldBounds();
                RecomposeHandle();
            }

            public override void RecomposeHandle()
            {
                Bounds.CalcWorldBounds();
                if (Bounds.InnerHeight <= 0 || totalHeight <= visibleHeight) return;
                currentHandleHeight = Math.Clamp(visibleHeight / totalHeight * (float)Bounds.InnerHeight,
                    Math.Min(10, (float)Bounds.InnerHeight), (float)Bounds.InnerHeight);
                currentHandlePosition = Math.Clamp(currentHandlePosition, 0, (float)Bounds.InnerHeight - currentHandleHeight);
                base.RecomposeHandle();
            }

            internal void Reset(float viewportHeight, float contentHeight)
            {
                visibleHeight = viewportHeight;
                totalHeight = contentHeight;
                currentHandlePosition = 0;
                currentHandleHeight = (float)Bounds.InnerHeight;
                RecomposeHandle();
                TriggerChanged();
            }

            public override void RenderInteractiveElements(float dt)
            {
                if (totalHeight <= visibleHeight) return;
                zOffset = -148;
                api.Render.PushScissor(Bounds, true);
                try { base.RenderInteractiveElements(dt); }
                finally { api.Render.PopScissor(); }
            }

            public override void OnMouseWheel(ICoreClientAPI api, MouseWheelEventArgs args)
            {
                if (Bounds.PointInside(api.Input.MouseX, api.Input.MouseY)) base.OnMouseWheel(api, args);
            }

            internal void Scroll(ICoreClientAPI api, MouseWheelEventArgs args) => base.OnMouseWheel(api, args);
        }

        private sealed class NetworkList : GuiElement
        {
            private const int RowHeight = 26;
            private const int OnlyWidth = 42;
            private readonly NetworkVisibility visibility;
            private readonly PanelScrollbar scrollbar;
            private readonly ElementBounds panelBounds;
            private readonly CairoFont font = CairoFont.WhiteSmallText().WithFontSize(14);
            private LoadedTexture texture;
            private NetworkFilterRow[] networks = Array.Empty<NetworkFilterRow>();
            private NetworkFilterRow[] matches = Array.Empty<NetworkFilterRow>();
            private string query = "";
            private float offset;
            private int pressedRow = -1;
            private bool pressedOnly;

            internal NetworkList(ICoreClientAPI capi, ElementBounds bounds, NetworkVisibility visibility,
                PanelScrollbar scrollbar, ElementBounds panelBounds) : base(capi, bounds)
            {
                this.visibility = visibility;
                this.scrollbar = scrollbar;
                this.panelBounds = panelBounds;
                texture = new LoadedTexture(capi);
            }

            internal void SetNetworks(NetworkFilterRow[] rows)
            {
                networks = rows.OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ToArray();
                Search(query);
            }

            internal void Search(string value)
            {
                query = value.Trim();
                matches = networks.Where(row => row.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
                pressedRow = -1;
                scrollbar.Reset((float)scaled(Bounds.fixedHeight),
                    (float)scaled(Math.Max(Bounds.fixedHeight, matches.Length * RowHeight)));
            }

            internal bool SetAllVisible(bool visible)
            {
                visibility.SetAllVisible(networks.Select(row => row.Name), visible);
                Redraw();
                return true;
            }

            internal void ScrollTo(float position)
            {
                offset = position;
                Redraw();
            }

            public override void ComposeElements(Context ctx, ImageSurface surface)
            {
                Bounds.CalcWorldBounds();
                Redraw();
            }

            public override void RenderInteractiveElements(float dt)
            {
                api.Render.Render2DTexturePremultipliedAlpha(texture.TextureId, Bounds, 51);
            }

            public override void OnMouseDownOnElement(ICoreClientAPI api, MouseEvent args)
            {
                pressedRow = args.Button == EnumMouseButton.Left ? RowAt(args) : -1;
                pressedOnly = IsOnly(args);
                args.Handled = true;
            }

            public override void OnMouseUpOnElement(ICoreClientAPI api, MouseEvent args)
            {
                int index = RowAt(args);
                if (args.Button != EnumMouseButton.Left || index < 0 ||
                    index != pressedRow || IsOnly(args) != pressedOnly) return;

                var row = matches[index];
                if (pressedOnly)
                    visibility.ShowOnly(networks.Select(entry => entry.Name), row.Name);
                else
                    visibility.SetVisible(row.Name, !visibility.IsVisible(row.Name));
                Redraw();
                args.Handled = true;
                api.Gui.PlaySound("toggleswitch");
            }

            public override void OnMouseUp(ICoreClientAPI api, MouseEvent args)
            {
                base.OnMouseUp(api, args);
                pressedRow = -1;
            }

            private int RowAt(MouseEvent args)
            {
                int index = (int)((args.Y - Bounds.absY + offset) / scaled(RowHeight));
                return index >= 0 && index < matches.Length ? index : -1;
            }

            private bool IsOnly(MouseEvent args) => args.X - Bounds.absX >= Bounds.InnerWidth - scaled(OnlyWidth + 4);

            public override void OnMouseWheel(ICoreClientAPI api, MouseWheelEventArgs args)
            {
                if (!panelBounds.PointInside(api.Input.MouseX, api.Input.MouseY)) return;
                scrollbar.Scroll(api, args);
                args.SetHandled(true);
            }

            private void Redraw()
            {
                if (Bounds.InnerWidth <= 0 || Bounds.InnerHeight <= 0) return;
                using var surface = new ImageSurface(Format.Argb32, (int)Bounds.InnerWidth, (int)Bounds.InnerHeight);
                using var ctx = new Context(surface);
                ctx.Antialias = Antialias.Best;
                font.SetupContext(ctx);
                ctx.SetSourceRGB(0.19, 0.15, 0.12);
                ctx.Paint();
                ctx.SetSourceRGB(0.97, 0.92, 0.82);
                double rowHeight = scaled(RowHeight);
                double baseline = (rowHeight - ctx.FontExtents.Height) / 2 + ctx.FontExtents.Ascent;

                if (matches.Length == 0)
                {
                    ctx.MoveTo(scaled(7), baseline);
                    ctx.ShowText(networks.Length == 0 ? "No networks to show" : "No matching networks");
                }

                for (int i = (int)(offset / rowHeight); i < matches.Length; i++)
                {
                    double y = i * rowHeight - offset;
                    if (y >= Bounds.InnerHeight) break;
                    var row = matches[i];
                    bool visible = visibility.IsVisible(row.Name);

                    ctx.SetSourceRGBA(1, 1, 1, i % 2 == 0 ? 0.05 : 0.02);
                    ctx.Rectangle(0, y, Bounds.InnerWidth, rowHeight);
                    ctx.Fill();

                    ctx.SetSourceRGBA(0.92, 0.87, 0.76, 0.85);
                    ctx.LineWidth = scaled(1);
                    ctx.Rectangle(scaled(7), y + scaled(7), scaled(12), scaled(12));
                    ctx.Stroke();
                    if (visible)
                    {
                        ctx.MoveTo(scaled(9), y + scaled(13));
                        ctx.LineTo(scaled(12), y + scaled(16));
                        ctx.LineTo(scaled(17), y + scaled(9));
                        ctx.Stroke();
                    }

                    ctx.SetSourceRGBA(row.Color.X, row.Color.Y, row.Color.Z, visible ? 1 : 0.45);
                    ctx.Rectangle(scaled(25), y + scaled(11), scaled(12), scaled(4));
                    ctx.Fill();

                    double onlyX = Bounds.InnerWidth - scaled(OnlyWidth + 4);
                    ctx.Save();
                    ctx.Rectangle(scaled(42), y, onlyX - scaled(46), rowHeight);
                    ctx.Clip();
                    ctx.SetSourceRGBA(0.97, 0.92, 0.82, visible ? 1 : 0.6);
                    ctx.MoveTo(scaled(42), y + baseline);
                    ctx.ShowText($"{row.Name} ({row.Count})");
                    ctx.Restore();

                    ctx.SetSourceRGBA(1, 1, 1, 0.11);
                    ctx.Rectangle(onlyX, y + scaled(4), scaled(OnlyWidth), scaled(18));
                    ctx.Fill();
                    ctx.SetSourceRGBA(0.97, 0.92, 0.82, 1);
                    ctx.MoveTo(onlyX + (scaled(OnlyWidth) - ctx.TextExtents("Only").XAdvance) / 2, y + baseline);
                    ctx.ShowText("Only");
                }

                api.Gui.LoadOrUpdateCairoTexture(surface, true, ref texture);
            }

            public override void Dispose()
            {
                texture.Dispose();
                base.Dispose();
            }
        }
    }
}
