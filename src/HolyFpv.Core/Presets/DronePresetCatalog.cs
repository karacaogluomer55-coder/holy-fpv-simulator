using System.Numerics;
using HolyFpv.Core.Components;
using HolyFpv.Core.Physics;

namespace HolyFpv.Core.Presets;

/// <summary>
/// Canonical factory stock quadcopter presets shipped with HOLY FPV.
/// </summary>
public static class DronePresetCatalog
{
    public const string Freestyle5In6SId = "freestyle_5in_6s";
    public const string Race5In6SId = "race_5in_6s";
    public const string Cinewhoop35In4SId = "cinewhoop_35in_4s";
    public const string LongRange7In6SId = "longrange_7in_6s";

    public static QuadParameters Freestyle5In6S => new()
    {
        Id = Freestyle5In6SId,
        Name = "5\" Freestyle 6S",
        IsStock = true,
        MassKg = 0.65f,
        InertiaDiag = new Vector3(0.0028f, 0.0048f, 0.0026f),
        ArmLengthM = 0.115f,
        MaxThrustPerMotorN = 11.5f,
        MotorTauUpSec = 0.022f,
        MotorTauDownSec = 0.035f,
        YawTorqueCoeff = 0.016f,
        DragCoeffBody = new Vector3(0.065f, 0.140f, 0.060f),
        PropwashIntensity = 0.35f,
        CellCount = 6,
        BatteryCapacityMah = 1300f,
        InternalResistanceOhm = 0.018f,
        CameraUptiltDeg = 25f,
        CameraFovDeg = 115f,
        RateProfile = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(180f, 670f, 0.55f),
            ActualPitch = new ActualAxisRates(180f, 670f, 0.55f),
            ActualYaw = new ActualAxisRates(160f, 540f, 0.45f),
            BetaflightRoll = new BetaflightAxisRates(1.0f, 0.70f, 0.0f),
            BetaflightPitch = new BetaflightAxisRates(1.0f, 0.70f, 0.0f),
            BetaflightYaw = new BetaflightAxisRates(1.0f, 0.65f, 0.0f),
        },
        PidGains = new PidGains(
            Roll: new PidAxisGains(0.095f, 0.16f, 0.0028f),
            Pitch: new PidAxisGains(0.105f, 0.17f, 0.0030f),
            Yaw: new PidAxisGains(0.130f, 0.20f, 0.0008f),
            DTermCutoffHz: 80f,
            IntegralLimit: 0.35f),
        MaxAngleDeg = 55f,
        WeightScale = 1.0f,
        ThrustScale = 1.0f,
        BuildSpec = DroneBuildSpec.Freestyle5In6S,
        MotorKv = 1950f,
        PropDiameterInches = 5.1f,
    };

    public static QuadParameters Race5In6S => new()
    {
        Id = Race5In6SId,
        Name = "5\" Race 6S",
        IsStock = true,
        MassKg = 0.50f,
        InertiaDiag = new Vector3(0.0020f, 0.0035f, 0.0019f),
        ArmLengthM = 0.110f,
        MaxThrustPerMotorN = 12.5f,
        MotorTauUpSec = 0.018f,
        MotorTauDownSec = 0.030f,
        YawTorqueCoeff = 0.018f,
        DragCoeffBody = new Vector3(0.055f, 0.120f, 0.050f),
        PropwashIntensity = 0.28f,
        CellCount = 6,
        BatteryCapacityMah = 1100f,
        InternalResistanceOhm = 0.015f,
        CameraUptiltDeg = 40f,
        CameraFovDeg = 120f,
        RateProfile = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(210f, 760f, 0.50f),
            ActualPitch = new ActualAxisRates(210f, 760f, 0.50f),
            ActualYaw = new ActualAxisRates(190f, 620f, 0.40f),
            BetaflightRoll = new BetaflightAxisRates(1.15f, 0.70f, 0.0f),
            BetaflightPitch = new BetaflightAxisRates(1.15f, 0.70f, 0.0f),
            BetaflightYaw = new BetaflightAxisRates(1.05f, 0.65f, 0.0f),
        },
        PidGains = new PidGains(
            Roll: new PidAxisGains(0.085f, 0.15f, 0.0024f),
            Pitch: new PidAxisGains(0.095f, 0.16f, 0.0026f),
            Yaw: new PidAxisGains(0.120f, 0.18f, 0.0006f),
            DTermCutoffHz: 95f,
            IntegralLimit: 0.35f),
        MaxAngleDeg = 65f,
        WeightScale = 1.0f,
        ThrustScale = 1.0f,
        BuildSpec = DroneBuildSpec.Race5In6S,
        MotorKv = 2450f,
        PropDiameterInches = 5.1f,
    };

    public static QuadParameters Cinewhoop35In4S => new()
    {
        Id = Cinewhoop35In4SId,
        Name = "3.5\" Cinewhoop 4S",
        IsStock = true,
        MassKg = 0.32f,
        InertiaDiag = new Vector3(0.00095f, 0.00165f, 0.00090f),
        ArmLengthM = 0.075f,
        MaxThrustPerMotorN = 4.0f,
        MotorTauUpSec = 0.026f,
        MotorTauDownSec = 0.040f,
        YawTorqueCoeff = 0.014f,
        DragCoeffBody = new Vector3(0.085f, 0.160f, 0.080f),
        PropwashIntensity = 0.45f,
        CellCount = 4,
        BatteryCapacityMah = 850f,
        InternalResistanceOhm = 0.024f,
        CameraUptiltDeg = 15f,
        CameraFovDeg = 110f,
        RateProfile = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(120f, 480f, 0.60f),
            ActualPitch = new ActualAxisRates(120f, 480f, 0.60f),
            ActualYaw = new ActualAxisRates(110f, 400f, 0.50f),
            BetaflightRoll = new BetaflightAxisRates(0.85f, 0.64f, 0.15f),
            BetaflightPitch = new BetaflightAxisRates(0.85f, 0.64f, 0.15f),
            BetaflightYaw = new BetaflightAxisRates(0.80f, 0.60f, 0.10f),
        },
        PidGains = new PidGains(
            Roll: new PidAxisGains(0.110f, 0.18f, 0.0032f),
            Pitch: new PidAxisGains(0.115f, 0.19f, 0.0034f),
            Yaw: new PidAxisGains(0.140f, 0.22f, 0.0008f),
            DTermCutoffHz: 70f,
            IntegralLimit: 0.35f),
        MaxAngleDeg = 45f,
        WeightScale = 1.0f,
        ThrustScale = 1.0f,
        BuildSpec = DroneBuildSpec.Cinewhoop35In4S,
        MotorKv = 3800f,
        PropDiameterInches = 3.5f,
    };

    public static QuadParameters LongRange7In6S => new()
    {
        Id = LongRange7In6SId,
        Name = "7\" Long-Range 6S",
        IsStock = true,
        MassKg = 0.783f,
        InertiaDiag = new Vector3(0.0046f, 0.0078f, 0.0042f),
        ArmLengthM = 0.162f,
        MaxThrustPerMotorN = 14.5f,
        MotorTauUpSec = 0.028f,
        MotorTauDownSec = 0.044f,
        YawTorqueCoeff = 0.022f,
        DragCoeffBody = new Vector3(0.072f, 0.155f, 0.066f),
        PropwashIntensity = 0.30f,
        CellCount = 6,
        BatteryCapacityMah = 2600f,
        InternalResistanceOhm = 0.028f,
        CameraUptiltDeg = 22f,
        CameraFovDeg = 118f,
        RateProfile = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(140f, 540f, 0.58f),
            ActualPitch = new ActualAxisRates(140f, 540f, 0.58f),
            ActualYaw = new ActualAxisRates(120f, 440f, 0.50f),
            BetaflightRoll = new BetaflightAxisRates(0.90f, 0.66f, 0.10f),
            BetaflightPitch = new BetaflightAxisRates(0.90f, 0.66f, 0.10f),
            BetaflightYaw = new BetaflightAxisRates(0.85f, 0.62f, 0.08f),
        },
        PidGains = new PidGains(
            Roll: new PidAxisGains(0.105f, 0.17f, 0.0032f),
            Pitch: new PidAxisGains(0.115f, 0.18f, 0.0034f),
            Yaw: new PidAxisGains(0.135f, 0.21f, 0.0009f),
            DTermCutoffHz: 90f,
            IntegralLimit: 0.35f),
        MaxAngleDeg = 50f,
        WeightScale = 1.0f,
        ThrustScale = 1.0f,
        BuildSpec = DroneBuildSpec.LongRange7In6S,
        MotorKv = 1300f,
        PropDiameterInches = 7.0f,
    };

    public static IReadOnlyList<QuadParameters> GetAllStock() =>
    [
        Freestyle5In6S,
        Race5In6S,
        Cinewhoop35In4S,
        LongRange7In6S,
    ];

    public static QuadParameters? GetStockById(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        if (string.Equals(id, Freestyle5In6SId, StringComparison.OrdinalIgnoreCase))
        {
            return Freestyle5In6S;
        }

        if (string.Equals(id, Race5In6SId, StringComparison.OrdinalIgnoreCase))
        {
            return Race5In6S;
        }

        if (string.Equals(id, Cinewhoop35In4SId, StringComparison.OrdinalIgnoreCase))
        {
            return Cinewhoop35In4S;
        }

        if (string.Equals(id, LongRange7In6SId, StringComparison.OrdinalIgnoreCase))
        {
            return LongRange7In6S;
        }

        return null;
    }
}
