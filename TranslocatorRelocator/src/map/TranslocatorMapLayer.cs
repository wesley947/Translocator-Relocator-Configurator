using System;
using System.Linq;
using Cairo;
using TranslocatorRelocator.src.config;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace TranslocatorRelocator.src.map
{
    public sealed class TranslocatorMapLayer : MapLayer
    {
        internal const string Code = "translocatorconfigurator-map";
        private const string VisibilitySetting = "translocatorconfiguratorMapVisible";
        private const string FilterComposerKey = "worldmap-layer-" + Code;
        private const float LineWidth = 2;
        private static readonly string[] LinePalette =
        {
            "#FFC857", "#64D8FF", "#FF83B3", "#F4EDD8"
        };

        private readonly ICoreClientAPI capi;
        private readonly WorldMapManager worldMap;
        private readonly IClientNetworkChannel channel;
        private readonly ParticleVisualConfig defaultColors = new();
        private readonly Vec4f[] modeColors = { new(), new(), new() };
        private readonly Vec4f dotOutline = new(0, 0, 0, 0.85f);
        private readonly Vec4f unknownModeColor = new(0.7f, 0.7f, 0.7f, 1f);
        private MapDrawing[] drawings = Array.Empty<MapDrawing>();
        private GuiElementMap requestedMap;
        private int requestId;
        private int requestedDimension;
        private LoadedTexture lineTexture;
        private LoadedTexture dotTexture;
        private bool triedDotTexture;
        private bool savedVisibility;
        private TranslocatorDotsToggle dotsToggle;
        private NetworkVisibility networkVisibility;
        private NetworkFilterPanel networkPanel;

        public override string Title => "Translocators";
        public override string LayerGroupCode => Code;
        public override EnumMapAppSide DataSide => EnumMapAppSide.Client;

        public TranslocatorMapLayer(ICoreAPI api, IWorldMapManager mapSink) : base(api, mapSink)
        {
            capi = (ICoreClientAPI)api;
            worldMap = (WorldMapManager)mapSink;
            channel = capi.ModLoader.GetModSystem<Core>().MapChannel;
            savedVisibility = capi.Settings.Bool.Get(VisibilitySetting, false);
            Active = savedVisibility;
        }

        public override void OnLoaded()
        {
            dotsToggle = worldMap.MapLayers.OfType<TranslocatorDotsToggle>().FirstOrDefault();
        }

        public override void OnTick(float dt)
        {
            SaveVisibility();
            var dialog = worldMap.worldMapDlg;
            var map = Active && capi.IsSinglePlayer && channel?.Connected == true &&
                dialog?.IsOpened() == true && dialog.DialogType == EnumDialogType.Dialog
                ? dialog.SingleComposer?.GetElement("mapElem") as GuiElementMap : null;
            if (networkPanel != null)
            {
                networkPanel.Enabled = map != null && networkVisibility != null;
                if (networkPanel.Enabled) networkPanel.Reposition();
            }

            if (map == null)
            {
                requestedMap = null;
                return;
            }

            int dimension = capi.World.Player.Entity.Pos.Dimension;
            if (map == requestedMap && dimension == requestedDimension) return;
            requestedMap = map;
            requestedDimension = dimension;
            drawings = Array.Empty<MapDrawing>();
            channel.SendPacket(new MapRequest { Id = ++requestId });
        }

        public override void ComposeDialogExtras(GuiDialogWorldMap dialog, GuiComposer mapComposer)
        {
            if (!capi.IsSinglePlayer) return;

            networkVisibility ??= new NetworkVisibility(capi.Settings.Strings, capi.World.SavegameIdentifier,
                capi.World.Player.PlayerUID);
            dialog.Composers[FilterComposerKey]?.Dispose();
            networkPanel = new NetworkFilterPanel(capi, FilterComposerKey,
                mapComposer.Bounds, networkVisibility, dialog);
            dialog.Composers[FilterComposerKey] = networkPanel.Composer;
        }

        internal static GuiComposer GetFilterPanel(GuiDialogWorldMap dialog)
        {
            return dialog.DialogType == EnumDialogType.Dialog &&
                dialog.Composers[FilterComposerKey] is { Enabled: true } panel ? panel : null;
        }

        public override void OnShutDown()
        {
            SaveVisibility();
        }

        private void SaveVisibility()
        {
            if (Active == savedVisibility) return;
            capi.Settings.Bool.Set(VisibilitySetting, Active, false);
            savedVisibility = Active;
        }

        internal static void ReceiveSnapshot(ICoreClientAPI api, MapSnapshot snapshot)
        {
            api.Event.EnqueueMainThreadTask(() =>
            {
                var layer = api.ModLoader.GetModSystem<WorldMapManager>()?.MapLayers
                    .OfType<TranslocatorMapLayer>().FirstOrDefault();
                if (layer == null || !layer.Active || layer.requestedMap == null || layer.requestId != snapshot.Id) return;
                layer.drawings = (snapshot.Networks ?? Array.Empty<MapNetwork>())
                    .Select((network, index) => new MapDrawing(network, LinePalette[index % LinePalette.Length]))
                    .ToArray();
                layer.networkPanel?.SetNetworks(layer.drawings.Select(drawing => drawing.Row).ToArray());
            }, Code);
        }

        public override void Render(GuiElementMap map, float dt)
        {
            if (!Active || !capi.IsSinglePlayer || map != requestedMap || drawings.Length == 0)
                return;

            if (lineTexture == null)
            {
                using var surface = new ImageSurface(Format.Argb32, 1, 1);
                using var context = new Context(surface);
                context.SetSourceRGB(1, 1, 1);
                context.Paint();
                lineTexture = new LoadedTexture(capi);
                capi.Gui.LoadOrUpdateCairoTexture(surface, false, ref lineTexture);
            }

            float width = (float)GuiElement.scaled(LineWidth);
            float mapX = (float)map.Bounds.renderX;
            float mapY = (float)map.Bounds.renderY;
            foreach (MapDrawing drawing in drawings)
            {
                if (networkVisibility?.IsVisible(drawing.Row.Name) == false) continue;
                for (int i = 0; i < drawing.Positions.Length; i++)
                    map.TranslateWorldPosToViewPos(drawing.Positions[i], ref drawing.ViewPositions[i]);

                foreach (var (from, to) in drawing.Routes)
                {
                    Vec2f start = drawing.ViewPositions[from];
                    Vec2f end = drawing.ViewPositions[to];
                    if (Math.Max(start.X, end.X) < 0 || Math.Min(start.X, end.X) > map.Bounds.InnerWidth ||
                        Math.Max(start.Y, end.Y) < 0 || Math.Min(start.Y, end.Y) > map.Bounds.InnerHeight)
                        continue;

                    float dx = end.X - start.X;
                    float dy = end.Y - start.Y;
                    float length = MathF.Sqrt(dx * dx + dy * dy);
                    if (length < 0.5f) continue;

                    capi.Render.GlPushMatrix();
                    try
                    {
                        capi.Render.GlTranslate(mapX + start.X, mapY + start.Y, 0);
                        capi.Render.GlRotate(MathF.Atan2(dy, dx) * (180f / MathF.PI), 0, 0, 1);
                        capi.Render.Render2DTexture(lineTexture.TextureId, 0, -width / 2, length, width, 57, drawing.Color);
                    }
                    finally
                    {
                        capi.Render.GlPopMatrix();
                    }
                }
            }

            if (dotsToggle?.Active == false) return;
            if (!triedDotTexture)
            {
                triedDotTexture = true;
                var waypoints = worldMap.MapLayers.OfType<WaypointMapLayer>().FirstOrDefault();
                if (waypoints?.WaypointIcons.TryGetValue("circle", out var loadCircle) == true)
                    dotTexture = loadCircle();
                if (dotTexture == null)
                    capi.Logger.Warning("Translocator map layer could not load the default waypoint dot.");
            }
            if (dotTexture == null) return;

            var colors = Core.ParticleVisuals ?? defaultColors;
            for (int i = 0; i < modeColors.Length; i++)
                ColorUtil.ToRGBAVec4f(ColorUtil.Hex2Int(colors.GetColor(i)) | unchecked((int)0xFF000000), ref modeColors[i]);

            float size = (float)GuiElement.scaled(17);
            float outline = (float)GuiElement.scaled(1);
            foreach (MapDrawing drawing in drawings)
            {
                if (networkVisibility?.IsVisible(drawing.Row.Name) == false) continue;
                for (int i = 0; i < drawing.Modes.Length; i++)
                {
                    var mode = drawing.Modes[i];
                    Vec2f pos = drawing.ViewPositions[i];
                    if (pos.X < -size || pos.X > map.Bounds.InnerWidth + size ||
                        pos.Y < -size || pos.Y > map.Bounds.InnerHeight + size)
                        continue;
                    float x = mapX + pos.X - size / 2;
                    float y = mapY + pos.Y - size / 2;
                    capi.Render.Render2DTexture(dotTexture.TextureId, x - outline, y - outline,
                        size + 2 * outline, size + 2 * outline, 58, dotOutline);
                    Vec4f color = mode == MapTravelMode.Unknown ? unknownModeColor : modeColors[(int)mode - 1];
                    capi.Render.Render2DTexture(dotTexture.TextureId, x, y, size, size, 59, color);
                }
            }
        }

        public override void Dispose()
        {
            lineTexture?.Dispose();
            dotTexture?.Dispose();
        }

        private sealed class MapDrawing
        {
            internal readonly Vec3d[] Positions;
            internal readonly Vec2f[] ViewPositions;
            internal readonly MapTravelMode[] Modes;
            internal readonly (int From, int To)[] Routes;
            internal readonly Vec4f Color;
            internal readonly NetworkFilterRow Row;

            internal MapDrawing(MapNetwork network, string color)
            {
                Positions = network.Nodes.Select(node => node.Position.ToVec3d().Add(0.5, 0, 0.5)).ToArray();
                ViewPositions = Positions.Select(_ => new Vec2f()).ToArray();
                Modes = network.Nodes.Select(node => node.Mode).ToArray();
                Routes = network.Routes().ToArray();
                Color = ColorUtil.ToRGBAVec4f(ColorUtil.Hex2Int(color) | unchecked((int)0xD9000000));
                Row = new NetworkFilterRow(network.Name, network.Nodes.Length, Color);
            }
        }
    }

    // The game supplies the toggle. The main layer draws dots after the route lines.
    public sealed class TranslocatorDotsToggle : MapLayer
    {
        internal const string Code = "translocatorconfigurator-dots";
        public override string Title => "Mode dots";
        public override string LayerGroupCode => Code;
        public override EnumMapAppSide DataSide => EnumMapAppSide.Client;

        public TranslocatorDotsToggle(ICoreAPI api, IWorldMapManager mapSink) : base(api, mapSink) { }
    }
}
