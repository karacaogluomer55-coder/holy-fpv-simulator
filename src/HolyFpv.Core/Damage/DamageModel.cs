using System.Numerics;

namespace HolyFpv.Core.Damage;

/// <summary>
/// Tracks per-motor collision damage (bent props and broken motors) and resulting frame vibration
/// for a 4-motor Quad-X airframe.
///
/// Motor index layout (right-handed Y-up: -Z forward, +Y up, +X right):
///   0 = Front-Left  (-X, -Z)
///   1 = Front-Right (+X, -Z)
///   2 = Rear-Left   (-X, +Z)
///   3 = Rear-Right  (+X, +Z)
/// </summary>
public sealed class DamageModel
{
    public const int MotorCount = 4;
    public const float PropBendImpulseThresholdNs = 4.5f;
    public const float MotorBreakImpulseThresholdNs = 12.0f;

    private const float BentPropMaxEfficiency = 0.85f;
    private const float BentPropMinEfficiency = 0.65f;

    private static readonly Vector3[] ArmDirections =
    [
        new Vector3(-0.70710678f, 0f, -0.70710678f), // 0: FL
        new Vector3( 0.70710678f, 0f, -0.70710678f), // 1: FR
        new Vector3(-0.70710678f, 0f,  0.70710678f), // 2: RL
        new Vector3( 0.70710678f, 0f,  0.70710678f), // 3: RR
    ];

    private readonly float[] _motorEfficiency = [1f, 1f, 1f, 1f];
    private readonly bool[] _propBent = new bool[MotorCount];
    private readonly bool[] _motorBroken = new bool[MotorCount];

    public float[] MotorEfficiency => _motorEfficiency;
    public bool[] PropBent => _propBent;
    public bool[] MotorBroken => _motorBroken;
    public float VibrationLevel { get; private set; }

    /// <summary>
    /// Applies a collision impulse at a body-local hit location.
    /// Does nothing when <paramref name="damageEnabled"/> is false (Unbreakable mode).
    /// </summary>
    public void ApplyImpact(float impulseNs, Vector3 localHitPoint, bool damageEnabled)
    {
        if (!damageEnabled || !float.IsFinite(impulseNs) || impulseNs < PropBendImpulseThresholdNs)
        {
            return;
        }

        Vector3 safeHit = new(
            float.IsFinite(localHitPoint.X) ? localHitPoint.X : 0f,
            float.IsFinite(localHitPoint.Y) ? localHitPoint.Y : 0f,
            float.IsFinite(localHitPoint.Z) ? localHitPoint.Z : 0f);

        int motorIndex = FindClosestMotorIndex(safeHit);

        if (impulseNs >= MotorBreakImpulseThresholdNs)
        {
            _motorBroken[motorIndex] = true;
            _propBent[motorIndex] = true;
            _motorEfficiency[motorIndex] = 0f;
        }
        else if (!_motorBroken[motorIndex])
        {
            float severity = Math.Clamp(
                (impulseNs - PropBendImpulseThresholdNs) / (MotorBreakImpulseThresholdNs - PropBendImpulseThresholdNs),
                0f,
                1f);
            float bentEfficiency = BentPropMaxEfficiency - ((BentPropMaxEfficiency - BentPropMinEfficiency) * severity);
            _motorEfficiency[motorIndex] = MathF.Min(_motorEfficiency[motorIndex], bentEfficiency);
            _propBent[motorIndex] = true;
        }

        RecalculateVibration();
    }

    public void Reset()
    {
        for (int i = 0; i < MotorCount; i++)
        {
            _motorEfficiency[i] = 1f;
            _propBent[i] = false;
            _motorBroken[i] = false;
        }

        VibrationLevel = 0f;
    }

    private static int FindClosestMotorIndex(Vector3 localHitPoint)
    {
        int bestIndex = 0;
        float bestDot = float.NegativeInfinity;

        for (int i = 0; i < MotorCount; i++)
        {
            Vector3 dir = ArmDirections[i];
            float dot = (localHitPoint.X * dir.X) + (localHitPoint.Z * dir.Z);
            if (dot > bestDot)
            {
                bestDot = dot;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    private void RecalculateVibration()
    {
        float vibration = 0f;
        for (int i = 0; i < MotorCount; i++)
        {
            if (_propBent[i])
            {
                float loss = 1f - Math.Clamp(_motorEfficiency[i], 0f, 1f);
                vibration += 0.22f + (0.18f * loss);
            }
        }

        VibrationLevel = Math.Clamp(vibration, 0f, 1f);
    }
}
