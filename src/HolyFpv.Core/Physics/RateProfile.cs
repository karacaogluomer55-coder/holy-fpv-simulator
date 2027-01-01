namespace HolyFpv.Core.Physics;

public enum ControlAxis
{
    Roll = 0,
    Pitch = 1,
    Yaw = 2,
}

public enum RateType
{
    Actual = 0,
    Betaflight = 1,
}

public readonly record struct ActualAxisRates(
    float CenterSensitivityDegPerSec = 180f,
    float MaxRateDegPerSec = 670f,
    float Expo = 0.55f);

public readonly record struct BetaflightAxisRates(
    float RcRate = 1.0f,
    float SuperRate = 0.70f,
    float RcExpo = 0.0f);

/// <summary>
/// Maps normalized stick deflection (-1..1) to target body angular rates using either
/// Actual rates or classic Betaflight rates.
/// </summary>
public sealed record RateProfile
{
    private const float DegToRad = MathF.PI / 180f;
    private const float MaxBetaflightSuperRate = 0.989f;

    public RateType Type { get; init; } = RateType.Actual;

    public ActualAxisRates ActualRoll { get; init; } = new(180f, 670f, 0.55f);
    public ActualAxisRates ActualPitch { get; init; } = new(180f, 670f, 0.55f);
    public ActualAxisRates ActualYaw { get; init; } = new(160f, 540f, 0.45f);

    public BetaflightAxisRates BetaflightRoll { get; init; } = new(1.0f, 0.70f, 0.0f);
    public BetaflightAxisRates BetaflightPitch { get; init; } = new(1.0f, 0.70f, 0.0f);
    public BetaflightAxisRates BetaflightYaw { get; init; } = new(1.0f, 0.70f, 0.0f);

    public float ComputeDegPerSec(float stickNormalized, ControlAxis axis)
    {
        float s = Math.Clamp(stickNormalized, -1f, 1f);
        if (s == 0f)
        {
            return 0f;
        }

        return Type switch
        {
            RateType.Actual => ComputeActualDegPerSec(s, GetActualAxis(axis)),
            RateType.Betaflight => ComputeBetaflightDegPerSec(s, GetBetaflightAxis(axis)),
            _ => throw new ArgumentOutOfRangeException(nameof(Type), Type, "Unsupported rate profile type."),
        };
    }

    public float ComputeRadPerSec(float stickNormalized, ControlAxis axis)
    {
        return ComputeDegPerSec(stickNormalized, axis) * DegToRad;
    }

    private ActualAxisRates GetActualAxis(ControlAxis axis) => axis switch
    {
        ControlAxis.Roll => ActualRoll,
        ControlAxis.Pitch => ActualPitch,
        ControlAxis.Yaw => ActualYaw,
        _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Unsupported control axis."),
    };

    private BetaflightAxisRates GetBetaflightAxis(ControlAxis axis) => axis switch
    {
        ControlAxis.Roll => BetaflightRoll,
        ControlAxis.Pitch => BetaflightPitch,
        ControlAxis.Yaw => BetaflightYaw,
        _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Unsupported control axis."),
    };

    private static float ComputeActualDegPerSec(float s, ActualAxisRates axisRates)
    {
        float a = MathF.Abs(s);
        float expo = Math.Clamp(axisRates.Expo, 0f, 1f);
        float a2 = a * a;
        float a5 = a2 * a2 * a;
        float expof = a * ((a5 * expo) + (a * (1f - expo)));

        float centerMovement = axisRates.CenterSensitivityDegPerSec * s;
        float stickMovement = MathF.Max(0f, axisRates.MaxRateDegPerSec - axisRates.CenterSensitivityDegPerSec)
            * MathF.Sign(s)
            * expof;

        return centerMovement + stickMovement;
    }

    private static float ComputeBetaflightDegPerSec(float s, BetaflightAxisRates axisRates)
    {
        float a = MathF.Abs(s);
        float rcExpo = Math.Clamp(axisRates.RcExpo, 0f, 1f);
        float superRate = Math.Clamp(axisRates.SuperRate, 0f, MaxBetaflightSuperRate);

        float rcCommandf = s * ((a * a * a * rcExpo) + (1f - rcExpo));
        float superFactor = 1f / (1f - (a * superRate));
        return 200f * axisRates.RcRate * rcCommandf * superFactor;
    }
}
