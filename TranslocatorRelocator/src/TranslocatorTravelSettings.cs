using ProtoBuf;

namespace TranslocatorRelocator.src
{
    internal enum TravelLanding
    {
        Unchanged,
        Inherit,
        Front,
        Pad,
        PadAndRepeat // Legacy traveltest.1 save value. Read as Pad.
    }

    [ProtoContract]
    internal sealed class NetworkTravelSettings
    {
        [ProtoMember(1)] public int ChargeUpTenths { get; set; } = TranslocatorChargeUp.ModDefault;
        [ProtoMember(2)] public TravelLanding Landing { get; set; } = TravelLanding.Front;

        public static bool IsLanding(TravelLanding landing) =>
            landing is TravelLanding.Front or TravelLanding.Pad;

        public static TravelLanding MigrateLanding(TravelLanding landing) =>
            landing == TravelLanding.PadAndRepeat ? TravelLanding.Pad : landing;

        public int EffectiveCharge(int padOverride) =>
            TranslocatorChargeUp.IsSupported(padOverride) ? padOverride : ChargeUpTenths;

        public TravelLanding EffectiveLanding(TravelLanding padOverride, bool isHome) =>
            isHome ? TravelLanding.Front : IsLanding(padOverride) ? padOverride : Landing;
    }

    [ProtoContract]
    internal sealed class TravelSettingsSnapshot
    {
        [ProtoMember(1)] public string Network { get; set; }
        [ProtoMember(2)] public int NetworkSize { get; set; }
        [ProtoMember(3)] public bool CanEditNetwork { get; set; }
        [ProtoMember(4)] public bool IsHome { get; set; }
        [ProtoMember(5)] public NetworkTravelSettings Defaults { get; set; } = new();
        [ProtoMember(6)] public int PadChargeOverride { get; set; }
        [ProtoMember(7)] public TravelLanding PadLandingOverride { get; set; } = TravelLanding.Inherit;
    }

    [ProtoContract]
    internal sealed class TravelSettingsEdit
    {
        [ProtoMember(1)] public string Network { get; set; }
        [ProtoMember(2)] public int NetworkCharge { get; set; }
        [ProtoMember(3)] public TravelLanding NetworkLanding { get; set; }
        // Zero means unchanged. -1 clears the override.
        [ProtoMember(4)] public int PadCharge { get; set; }
        [ProtoMember(5)] public TravelLanding PadLanding { get; set; }

        public bool HasDefaultsEdit => NetworkCharge != 0 || NetworkLanding != TravelLanding.Unchanged;
        public bool HasPadEdit => PadCharge != 0 || PadLanding != TravelLanding.Unchanged;
    }
}
