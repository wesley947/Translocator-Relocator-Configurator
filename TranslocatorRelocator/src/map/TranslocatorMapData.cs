using System;
using System.Collections.Generic;
using System.Linq;
using ProtoBuf;
using TranslocatorRelocator.src.block;
using TranslocatorRelocator.src.manager;
using Vintagestory.API.MathTools;

namespace TranslocatorRelocator.src.map
{
    internal enum MapTravelMode { Unknown, Random, GoHome, HomeBase }

    [ProtoContract]
    internal sealed class MapRequest
    {
        [ProtoMember(1)] public int Id { get; set; }
    }

    [ProtoContract]
    internal sealed class MapSnapshot
    {
        [ProtoMember(1)] public int Id { get; set; }
        [ProtoMember(2)] public MapNetwork[] Networks { get; set; }

        internal static MapSnapshot Build(RelocatedTranslocatorLinkManager links,
            TranslocatorHomeManager homes, int requestId, int dimension)
        {
            var networks = new List<MapNetwork>();
            var blocks = links.api.World.BlockAccessor;
            foreach (var (name, positions) in links.links.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                BlockPos home = homes.GetHome(name);
                var nodes = new List<MapNode>();
                foreach (BlockPos position in positions)
                {
                    if (position.dimension != dimension) continue;

                    bool known = links.TryGetMapTravelMode(position, out bool goHome);
                    if (blocks.GetChunkAtBlockPos(position) != null)
                    {
                        if (blocks.GetBlockEntity(position) is not BlockEntityRelocatedTranslocator entity)
                            continue;
                        goHome = entity.TravelsHome;
                        links.RecordMapTravelMode(position, goHome);
                        known = true;
                    }

                    nodes.Add(new MapNode
                    {
                        Position = position,
                        Mode = position.Equals(home) ? MapTravelMode.HomeBase :
                            !known ? MapTravelMode.Unknown :
                            goHome ? MapTravelMode.GoHome : MapTravelMode.Random
                    });
                }
                if (!nodes.Any(node => node.Mode == MapTravelMode.HomeBase))
                {
                    foreach (MapNode node in nodes)
                        if (node.Mode == MapTravelMode.GoHome) node.Mode = MapTravelMode.Random;
                }
                if (nodes.Count > 0)
                    networks.Add(new MapNetwork { Name = name, Nodes = nodes.ToArray() });
            }
            return new MapSnapshot { Id = requestId, Networks = networks.ToArray() };
        }
    }

    [ProtoContract]
    internal sealed class MapNetwork
    {
        [ProtoMember(1)] public string Name { get; set; }
        [ProtoMember(2)] public MapNode[] Nodes { get; set; }

        internal IEnumerable<(int From, int To)> Routes()
        {
            int home = Array.FindIndex(Nodes, node => node.Mode == MapTravelMode.HomeBase);
            for (int from = 0; from < Nodes.Length; from++)
            {
                switch (Nodes[from].Mode)
                {
                    case MapTravelMode.GoHome when home >= 0:
                        if (home > from) yield return (from, home);
                        break;

                    case MapTravelMode.Random:
                    case MapTravelMode.HomeBase:
                        for (int to = 0; to < Nodes.Length; to++)
                        {
                            if (to == from) continue;
                            var targetMode = Nodes[to].Mode;
                            if (to < from && (targetMode == MapTravelMode.Random ||
                                targetMode == MapTravelMode.HomeBase ||
                                (from == home && targetMode == MapTravelMode.GoHome)))
                                continue;
                            yield return (from, to);
                        }
                        break;
                }
            }
        }
    }

    [ProtoContract]
    internal sealed class MapNode
    {
        [ProtoMember(1)] public BlockPos Position { get; set; }
        [ProtoMember(2)] public MapTravelMode Mode { get; set; }
    }
}
