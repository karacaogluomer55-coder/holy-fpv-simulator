using System.Numerics;
using HolyFpv.Core.Presets;

namespace HolyFpv.Core.Physics;

public readonly record struct MotorStepResult(
    Vector3 LocalForce,
    Vector3 LocalTorque,
    float TotalThrustN);

/// <summary>
/// 4-motor Quad-X propulsion model with asymmetric 1st-order spool lag, quadratic thrust curve,
/// axial inflow attenuation, voltage sag scaling, damage degradation, and aerodynamic + inertial
/// yaw reaction torques.
///
/// Right-handed Y-up coordinate system (-Z forward, +Y up, +X right), standard Props-In layout:
///   0 = FL (-X, -Z), spins CW  (-Y), yaw reaction on body = +Y (CCW)
///   1 = FR (+X, -Z), spins CCW (+Y), yaw reaction on body = -Y (CW)
///   2 = RL (-X, +Z), spins CCW (+Y), yaw reaction on body = -Y (CW)
///   3 = RR (+X, +Z), spins CW  (-Y), yaw reaction on body = +Y (CCW)
///
/// Thrust torque signs (r x F, F = +T along +Y):
///   +X torque (nose up)    = d * ((T0 + T1) - (T2 + T3))
///   +Z torque (bank left)  = d * ((T1 + T3) - (T0 + T2))
///   -Z torque (bank right) = d * ((T0 + T2) - (T1 + T3))
///   +Y torque (yaw left)   = sum(YawReactionSigns[i] * (YawTorqueCoeff * T_i + I_prop * dOmega/dt))
/// </summary>
public sealed class MotorModel
{
    public const int MotorCount = 4;
    private const float InvSqrt2 = 0.70710678f;
    private const float InflowCoeff = 0.012f;
    private const float ReferenceArmLengthM = 0.115f;
    private const float ReferencePropInertiaKgM2 = 1.2e-5f;
    private const float RpmToRadPerSec = (2f * MathF.PI) / 60f;

    /// <summary>Propeller spin sign around +Y (+1 = CCW, -1 = CW) for Props-In Quad-X.</summary>
    public static readonly float[] SpinSigns = [-1f, 1f, 1f, -1f];

    /// <summary>Reaction torque sign on the airframe around +Y (opposite prop spin).</summary>
    public static readonly float[] YawReactionSigns = [1f, -1f, -1f, 1f];

    private readonly float[] _normalizedSpeed = new float[MotorCount];
    private readonly float[] _rpms = new float[MotorCount];
    private readonly float[] _thrustsN = new float[MotorCount];

    public float[] NormalizedSpeed => _normalizedSpeed;
    public float[] Rpms => _rpms;
    public float[] ThrustsN => _thrustsN;

    public static float GetMaxRpm(QuadParameters quad)
    {
        ArgumentNullException.ThrowIfNull(quad);
        return quad.CellCount >= 6 ? 42000f : 32000f;
    }

    public MotorStepResult Update(
        ReadOnlySpan<float> targetNormalized,
        QuadParameters quad,
        float voltageScale,
        ReadOnlySpan<float> damageEfficiency,
        float bodyAxialVelocityY,
        float dt)
    {
        ArgumentNullException.ThrowIfNull(quad);
        if (targetNormalized.Length < MotorCount)
        {
            throw new ArgumentException($"Expected at least {MotorCount} motor targets.", nameof(targetNormalized));
        }

        if (damageEfficiency.Length < MotorCount)
        {
            throw new ArgumentException($"Expected at least {MotorCount} efficiency values.", nameof(damageEfficiency));
        }

        if (dt <= 0f || !float.IsFinite(dt))
        {
            return new MotorStepResult(Vector3.Zero, Vector3.Zero, 0f);
        }

        float safeVoltageScale = float.IsFinite(voltageScale) ? Math.Clamp(voltageScale, 0.5f, 1.2f) : 1f;
        float safeAxialVel = float.IsFinite(bodyAxialVelocityY) ? bodyAxialVelocityY : 0f;
        float maxThrust = MathF.Max(0f, quad.EffectiveMaxThrustPerMotorN);
        float maxRpm = GetMaxRpm(quad);
        float maxOmega = maxRpm * RpmToRadPerSec;

        float armScale = quad.ArmLengthM > 0f ? quad.ArmLengthM / ReferenceArmLengthM : 1f;
        float propInertia = ReferencePropInertiaKgM2 * armScale * armScale;

        float totalThrustY = 0f;
        float yawTorqueY = 0f;

        for (int i = 0; i < MotorCount; i++)
        {
            float eff = float.IsFinite(damageEfficiency[i]) ? Math.Clamp(damageEfficiency[i], 0f, 1f) : 1f;
            float rawTarget = float.IsFinite(targetNormalized[i]) ? Math.Clamp(targetNormalized[i], -1f, 1f) : 0f;
            float target = eff <= 0f ? 0f : rawTarget;

            float current = _normalizedSpeed[i];
            bool accelerating = MathF.Abs(target) >= MathF.Abs(current);
            float tau = accelerating ? quad.MotorTauUpSec : quad.MotorTauDownSec;
            float alpha = tau > 1e-6f ? 1f - MathF.Exp(-dt / tau) : 1f;
            float next = current + ((target - current) * alpha);

            if (MathF.Abs(next) < 1e-6f && target == 0f)
            {
                next = 0f;
            }

            float prevOmega = current * maxOmega;
            float nextOmega = next * maxOmega;
            float dOmegaDt = (nextOmega - prevOmega) / dt;

            _normalizedSpeed[i] = next;
            _rpms[i] = MathF.Abs(next) * maxRpm;

            float dirSign = next >= 0f ? 1f : -1f;
            float axialSpeed = MathF.Max(0f, safeAxialVel * dirSign);
            float inflowAttenuation = 1f / (1f + (InflowCoeff * axialSpeed));

            float thrustMagnitude = maxThrust * (next * next) * safeVoltageScale * eff * inflowAttenuation;
            float signedThrust = dirSign * thrustMagnitude;
            _thrustsN[i] = signedThrust;

            totalThrustY += signedThrust;

            float motorYawReaction = YawReactionSigns[i] * ((quad.YawTorqueCoeff * signedThrust) + (propInertia * dOmegaDt));
            yawTorqueY += motorYawReaction;
        }

        float armOffset = MathF.Max(0f, quad.ArmLengthM) * InvSqrt2;
        float pitchTorqueX = armOffset * ((_thrustsN[0] + _thrustsN[1]) - (_thrustsN[2] + _thrustsN[3]));
        float rollTorqueZ = armOffset * ((_thrustsN[1] + _thrustsN[3]) - (_thrustsN[0] + _thrustsN[2]));

        return new MotorStepResult(
            LocalForce: new Vector3(0f, totalThrustY, 0f),
            LocalTorque: new Vector3(pitchTorqueX, yawTorqueY, rollTorqueZ),
            TotalThrustN: totalThrustY);
    }

    public void Reset()
    {
        for (int i = 0; i < MotorCount; i++)
        {
            _normalizedSpeed[i] = 0f;
            _rpms[i] = 0f;
            _thrustsN[i] = 0f;
        }
    }
}
