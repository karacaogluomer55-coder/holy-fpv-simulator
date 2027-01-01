using System.Numerics;
using HolyFpv.Core.Presets;

namespace HolyFpv.Core.Physics;

public readonly record struct AeroDragResult(
    Vector3 WorldDragForce,
    Vector3 LocalDragForce,
    Vector3 LocalPerturbationTorque,
    float PropwashLevel);

/// <summary>
/// Anisotropic body-local quadratic aerodynamic drag model with deterministic propwash
/// turbulence when descending into the quadcopter's own rotor wake.
/// </summary>
public sealed class AeroDragModel
{
    public const float AirDensityKgPerM3 = 1.225f;
    private const float PropwashDescentThresholdMps = -2.0f;
    private const float PropwashMotorThreshold = 0.25f;

    private float _previousAverageMotorOutput;
    private float _simTimeSec;

    public AeroDragResult Compute(
        Vector3 worldLinearVelocity,
        Quaternion orientation,
        QuadParameters quad,
        float averageMotorOutput,
        float dt)
    {
        ArgumentNullException.ThrowIfNull(quad);

        float safeDt = float.IsFinite(dt) && dt > 0f ? dt : 0f;
        _simTimeSec += safeDt;

        float safeAvgMotor = float.IsFinite(averageMotorOutput) ? Math.Clamp(averageMotorOutput, 0f, 1f) : 0f;
        float motorRiseRate = safeDt > 1e-6f
            ? MathF.Max(0f, (safeAvgMotor - _previousAverageMotorOutput) / safeDt)
            : 0f;
        _previousAverageMotorOutput = safeAvgMotor;

        Quaternion invOrientation = Quaternion.Conjugate(orientation);
        Vector3 localVelocity = Vector3.Transform(worldLinearVelocity, invOrientation);

        Vector3 dragCoeff = quad.DragCoeffBody;
        Vector3 localDrag = new(
            -0.5f * AirDensityKgPerM3 * dragCoeff.X * MathF.Abs(localVelocity.X) * localVelocity.X,
            -0.5f * AirDensityKgPerM3 * dragCoeff.Y * MathF.Abs(localVelocity.Y) * localVelocity.Y,
            -0.5f * AirDensityKgPerM3 * dragCoeff.Z * MathF.Abs(localVelocity.Z) * localVelocity.Z);

        float propwashLevel = 0f;
        if (localVelocity.Y < PropwashDescentThresholdMps && quad.PropwashIntensity > 0f)
        {
            float descentFactor = Math.Clamp((PropwashDescentThresholdMps - localVelocity.Y) / 10.0f, 0f, 1f);
            float demandFactor = Math.Clamp((safeAvgMotor - PropwashMotorThreshold) / 0.55f, 0f, 1f);
            float catchBoost = safeAvgMotor > 0.10f ? Math.Clamp(motorRiseRate * 0.20f, 0f, 0.5f) : 0f;
            float wakeExcitation = Math.Clamp(demandFactor + catchBoost, 0f, 1f);

            propwashLevel = Math.Clamp(descentFactor * wakeExcitation * quad.PropwashIntensity * 2.2f, 0f, 1f);
        }

        Vector3 localPerturbationTorque = Vector3.Zero;
        if (propwashLevel > 0f)
        {
            // Turbulent rotor wake adds extra drag opposing descent and lateral slip
            localDrag *= 1f + (0.65f * propwashLevel);

            // Deterministic high-frequency (17-29 Hz) propwash attitude wobble
            float amp = propwashLevel * 0.035f * MathF.Max(0.05f, quad.ArmLengthM) * MathF.Max(1f, quad.EffectiveMaxThrustPerMotorN);
            float t = _simTimeSec;
            localPerturbationTorque = new Vector3(
                amp * MathF.Sin((2f * MathF.PI * 23f * t) + 0.3f),
                amp * 0.25f * MathF.Sin((2f * MathF.PI * 17f * t) + 1.1f),
                amp * MathF.Cos((2f * MathF.PI * 29f * t) + 0.7f));
        }

        Vector3 worldDrag = Vector3.Transform(localDrag, orientation);
        return new AeroDragResult(worldDrag, localDrag, localPerturbationTorque, propwashLevel);
    }

    public void Reset()
    {
        _previousAverageMotorOutput = 0f;
        _simTimeSec = 0f;
    }
}
