namespace HolyFpv.Core.Builder;

/// <summary>
/// Placeable Stadium Track Builder object catalog (exact 12 items).
/// </summary>
public enum TrackObjectType
{
    RaceGate = 0,
    StartFinishArch = 1,
    DiveGate = 2,
    SlalomFlag = 3,
    ConcreteBlock = 4,
    ShippingContainer = 5,
    PipeTunnel = 6,
    FreestyleRamp = 7,
    ScaffoldingTower = 8,
    NeonRing = 9,
    TireBarrier = 10,
    FloodlightPole = 11,
}

/// <summary>
/// Surface material overrides for placed track builder objects (exact 9 items).
/// </summary>
public enum TrackMaterialId
{
    Default = 0,
    WeatheredConcrete = 1,
    RustedSteel = 2,
    CarbonFiber = 3,
    WoodCrate = 4,
    MirrorMetal = 5,
    NeonCyan = 6,
    NeonOrange = 7,
    NeonRed = 8,
}

/// <summary>
/// Stadium ground surface presets (exact 5 items).
/// </summary>
public enum GroundTextureId
{
    StadiumTurf = 0,
    WetAsphalt = 1,
    IndustrialConcrete = 2,
    DirtTrack = 3,
    DarkNeonGrid = 4,
}
