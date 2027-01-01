using System.Numerics;

namespace HolyFpv.Core.Physics;

public readonly record struct PidAxisGains(float P, float I, float D);

public sealed record PidGains(
    PidAxisGains Roll,
    PidAxisGains Pitch,
    PidAxisGains Yaw,
    float DTermCutoffHz = 80f,
    float IntegralLimit = 0.35f);

/// <summary>
/// 3-axis rate PID controller with D-on-measurement, 1st-order PT1 D-term low-pass filtering,
/// integral anti-windup clamping, and Betaflight-style Airmode authority handling.
///
/// Body-frame axis mapping (right-handed Y-up: -Z forward, +Y up, +X right):
///   X = Pitch (rotation about +X right axis)
///   Y = Yaw   (rotation about +Y up axis)
///   Z = Roll  (rotation about -Z forward axis)
/// </summary>
public sealed class PidController
{
    private const float LowThrottleAuthorityThreshold = 0.15f;

    private Vector3 _integral;
    private Vector3 _previousMeasured;
    private Vector3 _filteredDerivative;
    private bool _hasPreviousSample;

    public PidController(PidGains gains)
    {
        Gains = gains ?? throw new ArgumentNullException(nameof(gains));
    }

    public PidGains Gains { get; private set; }

    public void SetGains(PidGains gains)
    {
        Gains = gains ?? throw new ArgumentNullException(nameof(gains));
    }

    /// <summary>
    /// Computes normalized body-frame torque commands in [-1, 1] per axis (X=Pitch, Y=Yaw, Z=Roll).
    /// </summary>
    public Vector3 Update(
        Vector3 targetRateRadPerSec,
        Vector3 measuredRateRadPerSec,
        float throttle,
        bool airmodeEnabled,
        float dt)
    {
        if (dt <= 0f || !float.IsFinite(dt))
        {
            return Vector3.Zero;
        }

        float authority = airmodeEnabled
            ? 1f
            : Math.Clamp(throttle / LowThrottleAuthorityThreshold, 0f, 1f);

        PidAxisGains pitch = Gains.Pitch;
        PidAxisGains yaw = Gains.Yaw;
        PidAxisGains roll = Gains.Roll;

        Vector3 error = targetRateRadPerSec - measuredRateRadPerSec;

        var pTerm = new Vector3(
            error.X * pitch.P,
            error.Y * yaw.P,
            error.Z * roll.P);

        float iLimit = MathF.Max(0f, Gains.IntegralLimit);
        _integral = new Vector3(
            Math.Clamp(_integral.X + (error.X * pitch.I * dt * authority), -iLimit, iLimit),
            Math.Clamp(_integral.Y + (error.Y * yaw.I * dt * authority), -iLimit, iLimit),
            Math.Clamp(_integral.Z + (error.Z * roll.I * dt * authority), -iLimit, iLimit));

        Vector3 dTerm;
        if (!_hasPreviousSample)
        {
            _previousMeasured = measuredRateRadPerSec;
            _filteredDerivative = Vector3.Zero;
            _hasPreviousSample = true;
            dTerm = Vector3.Zero;
        }
        else
        {
            Vector3 rawDerivative = (measuredRateRadPerSec - _previousMeasured) / dt;
            _previousMeasured = measuredRateRadPerSec;

            if (Gains.DTermCutoffHz > 0f)
            {
                float rc = 1f / (2f * MathF.PI * Gains.DTermCutoffHz);
                float alpha = dt / (rc + dt);
                _filteredDerivative += alpha * (rawDerivative - _filteredDerivative);
            }
            else
            {
                _filteredDerivative = rawDerivative;
            }

            dTerm = new Vector3(
                -pitch.D * _filteredDerivative.X,
                -yaw.D * _filteredDerivative.Y,
                -roll.D * _filteredDerivative.Z);
        }

        Vector3 rawCommand = (pTerm + _integral + dTerm) * authority;
        return new Vector3(
            Math.Clamp(rawCommand.X, -1f, 1f),
            Math.Clamp(rawCommand.Y, -1f, 1f),
            Math.Clamp(rawCommand.Z, -1f, 1f));
    }

    public void Reset()
    {
        _integral = Vector3.Zero;
        _previousMeasured = Vector3.Zero;
        _filteredDerivative = Vector3.Zero;
        _hasPreviousSample = false;
    }
}
