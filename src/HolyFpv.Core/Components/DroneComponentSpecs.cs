using System.Numerics;

namespace HolyFpv.Core.Components;

/// <summary>
/// Carbon-fiber or ducted quadcopter frame specification with modular attachment coordinates
/// in right-handed Godot body space (-Z forward, +Y up, +X right).
/// </summary>
public sealed record DroneFrameSpec
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string ShortName { get; init; }
    public required string Description { get; init; }
    public required string ModelPath { get; init; }

    public float MassKg { get; init; }
    public float ArmLengthM { get; init; }
    public int WheelbaseMm { get; init; }
    public float PropSizeInches { get; init; }
    public Vector3 DragCoeffBody { get; init; }

    public float StackMountY { get; init; }
    public float BatteryMountY { get; init; }
    public float CameraMountZ { get; init; }
    public float CameraMountY { get; init; }
    public float VtxMountZ { get; init; }
    public float VtxMountY { get; init; }
    public float MotorMountY { get; init; }

    public bool IsDucted { get; init; }
    public float RecommendedMaxPropInches { get; init; }
}

/// <summary>
/// Flight Controller + 4-in-1 ESC stack specification.
/// </summary>
public sealed record FcEscStackSpec
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string ShortName { get; init; }
    public required string Description { get; init; }
    public required string ModelPath { get; init; }

    public float MassKg { get; init; }
    public int MountSizeMm { get; init; }
    public int EscCurrentRatingA { get; init; }
    public float DTermCutoffHz { get; init; }
    public float PidAuthorityScale { get; init; } = 1.0f;
    public float MotorResponseScale { get; init; } = 1.0f;
}

/// <summary>
/// Brushless FPV motor specification (per individual motor; quads mount 4 identical motors).
/// </summary>
public sealed record MotorSpec
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string ShortName { get; init; }
    public required string Description { get; init; }
    public required string ModelPath { get; init; }

    public required string StatorLabel { get; init; }
    public int Kv { get; init; }
    public float MassPerMotorKg { get; init; }
    public float BaseThrustScale { get; init; }
    public float MaxRpm6S { get; init; }
    public float MaxRpm4S { get; init; }
    public float TauUpSec { get; init; }
    public float TauDownSec { get; init; }
    public float YawTorqueCoeff { get; init; }
    public float SoundPitchScale { get; init; } = 1.0f;

    /// <summary>
    /// Local +Y offset from the motor mounting base to the propeller hub seat (meters).
    /// </summary>
    public float PropSeatHeightM { get; init; } = 0.019f;
}

/// <summary>
/// Matched set of 4 FPV propellers (2 CW + 2 CCW).
/// </summary>
public sealed record PropellerSpec
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string ShortName { get; init; }
    public required string Description { get; init; }
    public required string ModelPath { get; init; }

    public float DiameterInches { get; init; }
    public float PitchInches { get; init; }
    public int BladeCount { get; init; }
    public float SetMassKg { get; init; }
    public float ThrustMultiplier { get; init; } = 1.0f;
    public float DragMultiplier { get; init; } = 1.0f;
    public float PropwashMultiplier { get; init; } = 1.0f;
    public float TorqueMultiplier { get; init; } = 1.0f;
}

/// <summary>
/// LiPo or Li-Ion flight battery pack specification.
/// </summary>
public sealed record BatterySpec
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string ShortName { get; init; }
    public required string Description { get; init; }
    public required string ModelPath { get; init; }

    public int CellCount { get; init; }
    public float CapacityMah { get; init; }
    public float MassKg { get; init; }
    public float InternalResistanceOhm { get; init; }
    public int DischargeRatingC { get; init; }
}

/// <summary>
/// FPV camera, VTX, antenna, and optional action-camera payload specification.
/// </summary>
public sealed record CameraVtxSpec
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string ShortName { get; init; }
    public required string Description { get; init; }
    public required string ModelPath { get; init; }

    public float MassKg { get; init; }
    public float DefaultUptiltDeg { get; init; }
    public float DefaultFovDeg { get; init; }
    public bool HasActionCam { get; init; }
    public bool IsDigitalStyle { get; init; }
}

/// <summary>
/// Serializable 6-slot modular drone build specification referencing IDs in <see cref="DroneComponentCatalog"/>.
/// Defaults to the canonical 5" Freestyle 6S build.
/// </summary>
public sealed record DroneBuildSpec
{
    public string FrameId { get; init; } = DroneComponentCatalog.DefaultFrameId;
    public string StackId { get; init; } = DroneComponentCatalog.DefaultStackId;
    public string MotorId { get; init; } = DroneComponentCatalog.DefaultMotorId;
    public string PropId { get; init; } = DroneComponentCatalog.DefaultPropId;
    public string BatteryId { get; init; } = DroneComponentCatalog.DefaultBatteryId;
    public string CameraVtxId { get; init; } = DroneComponentCatalog.DefaultCameraVtxId;

    public static DroneBuildSpec Freestyle5In6S => new();

    public static DroneBuildSpec Race5In6S => new()
    {
        FrameId = DroneComponentCatalog.FrameRace5InId,
        StackId = DroneComponentCatalog.StackH765ARaceId,
        MotorId = DroneComponentCatalog.Motor22072450KvId,
        PropId = DroneComponentCatalog.Prop51493BRaceId,
        BatteryId = DroneComponentCatalog.Battery6S1100Id,
        CameraVtxId = DroneComponentCatalog.CamRaceMicroId,
    };

    public static DroneBuildSpec Cinewhoop35In4S => new()
    {
        FrameId = DroneComponentCatalog.FrameCinewhoop35InId,
        StackId = DroneComponentCatalog.StackF440A20x20Id,
        MotorId = DroneComponentCatalog.Motor14043800KvId,
        PropId = DroneComponentCatalog.Prop35255BCineId,
        BatteryId = DroneComponentCatalog.Battery4S850Id,
        CameraVtxId = DroneComponentCatalog.CamHdActionId,
    };

    public static DroneBuildSpec LongRange7In6S => new()
    {
        FrameId = DroneComponentCatalog.FrameLongRange7InId,
        StackId = DroneComponentCatalog.StackF755A30x30Id,
        MotorId = DroneComponentCatalog.Motor28061300KvId,
        PropId = DroneComponentCatalog.Prop70403BLrId,
        BatteryId = DroneComponentCatalog.Battery6S2600LiIonId,
        CameraVtxId = DroneComponentCatalog.CamHdActionId,
    };
}

/// <summary>
/// Computed performance summary and hardware compatibility diagnostics for a <see cref="DroneBuildSpec"/>.
/// </summary>
public sealed record DroneBuildSummary
{
    public float TotalMassKg { get; init; }
    public float TotalThrustN { get; init; }
    public float MaxThrustPerMotorN { get; init; }
    public float ThrustToWeightRatio { get; init; }
    public float EstimatedHoverThrottlePercent { get; init; }
    public float EstimatedFlightMinutes { get; init; }
    public string? CompatibilityWarning { get; init; }

    public bool HasCompatibilityWarning => !string.IsNullOrWhiteSpace(CompatibilityWarning);
}
