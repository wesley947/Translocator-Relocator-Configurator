using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;

namespace TranslocatorRelocator.src.block
{
    public partial class BlockEntityRelocatedTranslocator
    {
        private const string ChargeOverrideKey = "trfChargeUpOverrideTenths";
        private const string LandingOverrideKey = "trfLandingOverride";
        private const string ArrivalHoldKey = "trfHeldArrival";
        private int chargeOverride;
        private TravelLanding landingOverride = TravelLanding.Inherit;
        private readonly Dictionary<long, Trip> trips = new();
        private readonly Dictionary<long, (Entity Entity, long Started)> heldArrivals = new();
        private readonly List<long> expiredArrivals = new();
        private readonly HashSet<long> canceledTrips = new();
        private static readonly (int X, int Z)[] NearbyExits =
        {
            (0, -1), (0, 1), (-1, 0), (1, 0), (-1, -1), (1, -1), (-1, 1), (1, 1)
        };

        private sealed class Trip
        {
            public BlockPos Destination;
            public bool GoHome;
            public long LastLoadRequest = -1000;
            public BlockEntityRelocatedTranslocator HoldOnArrival;
        }

        private NetworkTravelSettings NetworkDefaults => Core.linkManager.GetTravelSettings(linkKey);
        private bool IsHome => Core.homeManager.IsHome(Pos, linkKey);
        private bool CanEditNetworkDefaults()
        {
            if (string.IsNullOrEmpty(linkKey)) return false;
            var home = Core.homeManager.GetHome(linkKey);
            return home == null || home.Equals(Pos);
        }

        private TravelSettingsSnapshot MakeTravelSettingsSnapshot() => new()
        {
            Network = linkKey,
            NetworkSize = Core.linkManager.CountForNetwork(linkKey),
            CanEditNetwork = CanEditNetworkDefaults(),
            IsHome = IsHome,
            Defaults = NetworkDefaults,
            PadChargeOverride = chargeOverride,
            PadLandingOverride = landingOverride
        };

        private void ApplyTravelSettings(IServerPlayer player, byte[] data)
        {
            if (!Api.World.Claims.TryAccess(player, Pos, EnumBlockAccessFlags.Use)) return;
            var edit = SerializerUtil.Deserialize<TravelSettingsEdit>(data);
            if (edit == null || (!edit.HasDefaultsEdit && !edit.HasPadEdit)) return;
            ReconcileNetworkName();
            if ((edit.Network ?? "") != (linkKey ?? "") ||
                (edit.HasDefaultsEdit && !CanEditNetworkDefaults()) ||
                (edit.PadLanding != TravelLanding.Unchanged && IsHome))
            {
                Notify(player, "Travel settings have changed. Reopen the Configurator and try again.");
                return;
            }
            if ((edit.NetworkCharge != 0 && !TranslocatorChargeUp.IsSupported(edit.NetworkCharge)) ||
                (edit.PadCharge != 0 && edit.PadCharge != -1 && !TranslocatorChargeUp.IsSupported(edit.PadCharge)) ||
                (edit.NetworkLanding != TravelLanding.Unchanged && !NetworkTravelSettings.IsLanding(edit.NetworkLanding)) ||
                (edit.PadLanding != TravelLanding.Unchanged && edit.PadLanding != TravelLanding.Inherit &&
                    !NetworkTravelSettings.IsLanding(edit.PadLanding)))
            {
                Notify(player, "Choose a supported charge-up time and landing setting.");
                return;
            }

            if (edit.HasDefaultsEdit)
            {
                var previous = NetworkDefaults;
                Core.linkManager.SetTravelSettings(linkKey, edit.NetworkCharge == 0 ? previous.ChargeUpTenths : edit.NetworkCharge,
                    edit.NetworkLanding == TravelLanding.Unchanged ? previous.Landing : edit.NetworkLanding);
            }
            if (edit.PadCharge != 0) chargeOverride = Math.Max(0, edit.PadCharge);
            if (edit.PadLanding != TravelLanding.Unchanged) landingOverride = edit.PadLanding;
            RefreshChargeUp();
            Api.World.BlockAccessor.GetChunkAtBlockPos(Pos)?.MarkModified();
            MarkDirty();
            Notify(player, "Travel settings saved.");
        }

        private void RefreshChargeUp()
        {
            int effective = NetworkDefaults.EffectiveCharge(chargeOverride);
            if (effective == chargeUpTenths) return;
            SetChargeUp(effective);
            MarkDirty();
        }

        private void ReadTravelAttributes(ITreeAttribute tree)
        {
            int oldCharge = tree.GetInt(TranslocatorChargeUp.Attribute);
            chargeOverride = tree.GetInt(ChargeOverrideKey, oldCharge == TranslocatorChargeUp.ModDefault ? 0 : oldCharge);
            if (!TranslocatorChargeUp.IsSupported(chargeOverride)) chargeOverride = 0;
            var landing = NetworkTravelSettings.MigrateLanding((TravelLanding)tree.GetInt(LandingOverrideKey));
            landingOverride = NetworkTravelSettings.IsLanding(landing) ? landing : TravelLanding.Inherit;
            SetChargeUp(oldCharge);
        }

        private void WriteTravelAttributes(ITreeAttribute tree)
        {
            tree.SetInt(TranslocatorChargeUp.Attribute, chargeUpTenths);
            tree.SetInt(ChargeOverrideKey, chargeOverride);
            tree.SetInt(LandingOverrideKey, (int)landingOverride);
        }

        public override Vec3d GetTarget(Entity entity)
        {
            if (Api.Side != EnumAppSide.Server || !tpingEntities.TryGetValue(entity.EntityId, out var charge)) return null;
            if (ShouldHoldArrival(entity))
            {
                canceledTrips.Add(entity.EntityId);
                return null;
            }
            if (!trips.TryGetValue(entity.EntityId, out var trip))
            {
                var home = Core.homeManager.GetHome(linkKey);
                bool goHome = travelHome && home != null && !home.Equals(Pos) && home.dimension == Pos.dimension;
                var destinations = Core.linkManager.GetLinksForKey(Pos, linkKey)?
                    .Where(destination => destination.dimension == Pos.dimension).ToArray();
                if (destinations is not { Length: > 0 })
                    return CancelTrip(entity, "This network has no destination.");
                trip = new Trip
                {
                    Destination = goHome ? home : destinations[Api.World.Rand.Next(destinations.Length)],
                    GoHome = goHome
                };
                trips.Add(entity.EntityId, trip);
            }

            var blocks = Api.World.BlockAccessor;
            BlockPos destination = trip.Destination;
            if (!Core.linkManager.rtData.TryGetValue(destination, out var registered) || registered != linkKey)
                return CancelTrip(entity, "The destination left this network. Step off and try again.");
            if (charge.SecondsPassed < 1f) return null;
            if (blocks.GetChunkAtBlockPos(destination) == null)
            {
                if (charge.SecondsPassed > TeleportWarmupSec + 5f)
                    return CancelTrip(entity, "The destination did not load. Step off and try again.");
                RequestTripColumn(trip, destination);
                return null;
            }
            if (charge.SecondsPassed <= TeleportWarmupSec) return null;
            if (blocks.GetBlockEntity(destination) is not BlockEntityRelocatedTranslocator receiver)
                return CancelTrip(entity, "The destination translocator is missing. Step off and try again.");

            bool frontOnly = trip.GoHome || Core.homeManager.IsHome(destination, linkKey);
            TravelLanding landing = NetworkDefaults.EffectiveLanding(receiver.landingOverride, frontOnly);
            var center = destination.ToVec3d().Add(0.5, 0, 0.5);
            if (landing == TravelLanding.Pad)
            {
                float padHeight = receiver.Block.GetCollisionBoxes(blocks, destination)?
                    .Select(box => box.Y2).DefaultIfEmpty(.125f).Max() ?? .125f;
                var pad = center.AddCopy(0, padHeight + .001, 0);
                if (IsClearLanding(entity, pad, false))
                {
                    if (entity is not EntityPlayer)
                        trip.HoldOnArrival = receiver;
                    return pad;
                }
            }

            BlockFacing facing = BlockFacing.FromCode(receiver.Block.Variant?["side"])?.Opposite ?? BlockFacing.NORTH;
            var frontFeet = destination.AddCopy(facing.Normali.X, 1, facing.Normali.Z);
            if (charge.SecondsPassed <= TeleportWarmupSec + 5f && blocks.IsValidPos(frontFeet) &&
                blocks.GetChunkAtBlockPos(frontFeet) == null)
            {
                RequestTripColumn(trip, frontFeet);
                return null;
            }
            var front = FindClearExit(entity, center, facing.Normali.X, facing.Normali.Z);
            if (front != null) return front;
            foreach (var (x, z) in NearbyExits)
            {
                if (x == facing.Normali.X && z == facing.Normali.Z) continue;
                var fallback = FindClearExit(entity, center, x, z);
                if (fallback != null) return fallback;
            }
            return CancelTrip(entity, "The destination has no clear landing space. Step off and try again.");
        }

        private void RequestTripColumn(Trip trip, BlockPos position)
        {
            long now = Api.World.ElapsedMilliseconds;
            if (now - trip.LastLoadRequest < 1000) return;
            trip.LastLoadRequest = now;
            int size = sapi.WorldManager.ChunkSize;
            sapi.WorldManager.LoadChunkColumnPriority(position.X / size, position.Z / size);
        }

        private Vec3d FindClearExit(Entity entity, Vec3d center, int x, int z)
        {
            var raised = center.AddCopy(x, 1, z);
            if (IsClearLanding(entity, raised, true)) return raised;
            var low = center.AddCopy(x, .001, z);
            return IsClearLanding(entity, low, true) ? low : null;
        }

        private bool IsClearLanding(Entity entity, Vec3d target, bool needsFloor)
        {
            var world = Api.World;
            var blocks = world.BlockAccessor;
            var feet = target.AsBlockPos;
            if (!blocks.IsValidPos(feet) || blocks.GetChunkAtBlockPos(feet) == null ||
                world.CollisionTester.IsColliding(blocks, entity.CollisionBox, target, false)) return false;
            if (!needsFloor) return true;

            var footprint = new Cuboidf(entity.CollisionBox.X1, -1.05f, entity.CollisionBox.Z1,
                entity.CollisionBox.X2, 0, entity.CollisionBox.Z2);
            Block floor = world.CollisionTester.GetCollidingBlock(blocks, footprint, target, false);
            return floor != null && floor is not BlockRelocatedTranslocator;
        }

        private Vec3d CancelTrip(Entity entity, string message)
        {
            canceledTrips.Add(entity.EntityId);
            HoldArrival(entity);
            if (entity is EntityPlayer player && player.Player is IServerPlayer serverPlayer)
                Notify(serverPlayer, message);
            return null;
        }

        private void FinishTravelTick()
        {
            if (canceledTrips.Count != 0)
            {
                foreach (long id in canceledTrips) tpingEntities.Remove(id);
                canceledTrips.Clear();
                if (tpingEntities.Count == 0 && somebodyIsTeleporting)
                {
                    somebodyIsTeleporting = false;
                    MarkDirty();
                }
            }
            if (trips.Count != 0)
            {
                foreach (long id in trips.Keys.Where(id => !tpingEntities.ContainsKey(id)).ToArray())
                    trips.Remove(id);
            }
        }

        private string HoldPosition => $"{Pos.X},{Pos.InternalY},{Pos.Z}";

        private bool ShouldHoldArrival(Entity entity)
        {
            string heldPosition = entity.WatchedAttributes.GetString(ArrivalHoldKey);
            return heldPosition != null && heldPosition == HoldPosition;
        }

        private void HoldCompletedArrival(Entity entity)
        {
            if (trips.TryGetValue(entity.EntityId, out var trip))
                trip.HoldOnArrival?.HoldArrival(entity);
        }

        private void HoldArrival(Entity entity)
        {
            heldArrivals[entity.EntityId] = (entity, Api.World.ElapsedMilliseconds);
            entity.WatchedAttributes.SetString(ArrivalHoldKey, HoldPosition);
        }

        private bool RemainsOnPad(Entity entity)
        {
            var position = entity.Pos;
            var box = entity.CollisionBox;
            return position.Dimension == Pos.dimension && position.Y >= Pos.Y - .1 && position.Y < Pos.Y + .75
                && position.X + box.X2 > Pos.X && position.X + box.X1 < Pos.X + 1
                && position.Z + box.Z2 > Pos.Z && position.Z + box.Z1 < Pos.Z + 1;
        }

        private void ReleaseDepartedArrivals()
        {
            if (heldArrivals.Count == 0) return;
            long now = Api.World.ElapsedMilliseconds;
            foreach (var (id, held) in heldArrivals)
            {
                if (!held.Entity.Teleporting && now - held.Started > 500 &&
                    (!held.Entity.Alive || !RemainsOnPad(held.Entity)))
                {
                    if (ShouldHoldArrival(held.Entity)) held.Entity.WatchedAttributes.RemoveAttribute(ArrivalHoldKey);
                    expiredArrivals.Add(id);
                }
            }
            foreach (long id in expiredArrivals) heldArrivals.Remove(id);
            expiredArrivals.Clear();
        }

        private void ClearHeldArrivals()
        {
            foreach (var held in heldArrivals.Values)
            {
                if (ShouldHoldArrival(held.Entity)) held.Entity.WatchedAttributes.RemoveAttribute(ArrivalHoldKey);
            }
            heldArrivals.Clear();
        }
    }
}
