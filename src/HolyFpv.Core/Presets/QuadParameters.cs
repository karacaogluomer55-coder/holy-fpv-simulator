using System.Numerics;
using System.Text.Json.Serialization;
using HolyFpv.Core.Components;
using HolyFpv.Core.Physics;

namespace HolyFpv.Core.Presets;

/// <summary>
/// Complete physical, electrical, camera, rate, and PID specification for a quadcopter preset.
/// Body axes use right-handed Y-up coordinates (-Z forward, +Y up, +X right).
/// </summary>
public sealed record QuadParameters
{
    private const float StandardGravityMps2 = 9.81f;
    private const float FloatCompareEpsilon = 1e-5f;

    public required string Id { get; init; }
    public required string Name { get; init; }
    public bool IsStock { get; init; }

    public float MassKg { get; init; }
    public Vector3 InertiaDiag { get; init; }
    public float ArmLengthM { get; init; }
    public float MaxThrustPerMotorN { get; init; }
    public float MotorTauUpSec { get; init; }
    public float MotorTauDownSec { get; init; }
    public float YawTorqueCoeff { get; init; }
    public Vector3 DragCoeffBody { get; init; }
    public float PropwashIntensity { get; init; }

    public int CellCount { get; init; }
    public float BatteryCapacityMah { get; init; }
    public float InternalResistanceOhm { get; init; }

    public float CameraUptiltDeg { get; init; }
    public float CameraFovDeg { get; init; }

    public required RateProfile RateProfile { get; init; }
    public required PidGains PidGains { get; init; }
    public float MaxAngleDeg { get; init; } = 55f;
    public bool AirmodeEnabled { get; init; } = true;
    public float ThrottleMid { get; init; } = 0.35f;
    public float ThrottleExpo { get; init; } = 0.25f;

    public float WeightScale { get; init; } = 1.0f;
    public float ThrustScale { get; init; } = 1.0f;

    public DroneBuildSpec? BuildSpec { get; init; }
    public float MotorKv { get; init; } = 1950f;
    public float PropDiameterInches { get; init; } = 5.1f;

    [JsonIgnore]
    public float EffectiveMassKg => MassKg * WeightScale;

    [JsonIgnore]
    public float EffectiveMaxThrustPerMotorN => MaxThrustPerMotorN * ThrustScale;

    [JsonIgnore]
    public float ThrustToWeightRatio =>
        EffectiveMassKg > 0f
            ? (4f * EffectiveMaxThrustPerMotorN) / (EffectiveMassKg * StandardGravityMps2)
            : 0f;

    /// <summary>
    /// Returns true if any physical, propulsion, aerodynamic, or battery parameter differs from
    /// the given stock reference preset. Pilot ergonomics (rates, PIDs, camera uptilt/FOV, name)
    /// do not count as custom physics modifications for Time Trial rankings.
    /// </summary>
    public bool HasCustomPhysicsModifications(QuadParameters stock)
    {
        ArgumentNullException.ThrowIfNull(stock);

        return !NearlyEqual(MassKg, stock.MassKg)
            || !NearlyEqual(InertiaDiag, stock.InertiaDiag)
            || !NearlyEqual(ArmLengthM, stock.ArmLengthM)
            || !NearlyEqual(MaxThrustPerMotorN, stock.MaxThrustPerMotorN)
            || !NearlyEqual(MotorTauUpSec, stock.MotorTauUpSec)
            || !NearlyEqual(MotorTauDownSec, stock.MotorTauDownSec)
            || !NearlyEqual(YawTorqueCoeff, stock.YawTorqueCoeff)
            || !NearlyEqual(DragCoeffBody, stock.DragCoeffBody)
            || !NearlyEqual(PropwashIntensity, stock.PropwashIntensity)
            || CellCount != stock.CellCount
            || !NearlyEqual(BatteryCapacityMah, stock.BatteryCapacityMah)
            || !NearlyEqual(InternalResistanceOhm, stock.InternalResistanceOhm)
            || !NearlyEqual(WeightScale, stock.WeightScale)
            || !NearlyEqual(ThrustScale, stock.ThrustScale);
    }

    private static bool NearlyEqual(float a, float b) => MathF.Abs(a - b) <= FloatCompareEpsilon;

    private static bool NearlyEqual(Vector3 a, Vector3 b) =>
        NearlyEqual(a.X, b.X) && NearlyEqual(a.Y, b.Y) && NearlyEqual(a.Z, b.Z);
}
