using HolyFpv.Core.Presets;

namespace HolyFpv.Core.Physics;

/// <summary>
/// LiPo battery discharge and internal-resistance voltage sag model supporting 4S, 6S, and
/// arbitrary cell counts.
///
/// Per-cell milestones:
///   Full:     4.20 V/cell (6S = 25.2 V, 4S = 16.8 V)
///   Low:      3.50 V/cell (6S = 21.0 V, 4S = 14.0 V)
///   Critical: 3.30 V/cell (6S = 19.8 V, 4S = 13.2 V)
/// </summary>
public sealed class BatteryModel
{
    public const float FullCellVoltage = 4.20f;
    public const float LowCellVoltage = 3.50f;
    public const float CriticalCellVoltage = 3.30f;

    /// <summary>
    /// Fresh-pack load-rated reference cell voltage used to compute <see cref="VoltageScale"/>
    /// so nominal hover thrust matches rated thrust within ~1-2% while punch-outs sag smoothly.
    /// </summary>
    public const float ReferenceNominalCellVoltage = 4.10f;

    public const float MinVoltageScale = 0.65f;
    public const float MaxVoltageScale = 1.05f;

    private const float AvionicsIdleAmps = 1.2f;
    private const float MinLoadedCellVoltage = 2.80f;

    public float StateOfCharge { get; private set; } = 1.0f;
    public float BatteryPercent => StateOfCharge * 100f;
    public float OpenCircuitVoltage { get; private set; }
    public float Voltage { get; private set; }
    public float CellVoltage { get; private set; }
    public float CurrentAmps { get; private set; }
    public float VoltageScale { get; private set; } = 1.0f;

    public void Reset(QuadParameters quad)
    {
        ArgumentNullException.ThrowIfNull(quad);
        int cells = Math.Max(1, quad.CellCount);
        StateOfCharge = 1.0f;
        CurrentAmps = AvionicsIdleAmps;
        OpenCircuitVoltage = cells * FullCellVoltage;
        float rInt = MathF.Max(0f, quad.InternalResistanceOhm);
        Voltage = MathF.Max(cells * MinLoadedCellVoltage, OpenCircuitVoltage - (CurrentAmps * rInt));
        CellVoltage = Voltage / cells;
        VoltageScale = ComputeVoltageScale(Voltage, cells);
    }

    public float Update(
        ReadOnlySpan<float> motorNormalized,
        QuadParameters quad,
        bool infiniteBattery,
        float dt)
    {
        ArgumentNullException.ThrowIfNull(quad);

        int cells = Math.Max(1, quad.CellCount);
        float safeDt = float.IsFinite(dt) && dt > 0f ? dt : 0f;

        // Estimate current draw from motor demand (aerodynamic + copper losses ~ |u|^2.2)
        float nominalPackVoltageForPower = cells * 3.7f;
        float maxAmpsPerMotor = (MathF.Max(0f, quad.EffectiveMaxThrustPerMotorN) * 58f) / MathF.Max(1f, nominalPackVoltageForPower);

        float motorCurrent = 0f;
        for (int i = 0; i < motorNormalized.Length; i++)
        {
            float mag = float.IsFinite(motorNormalized[i]) ? Math.Clamp(MathF.Abs(motorNormalized[i]), 0f, 1f) : 0f;
            if (mag > 0f)
            {
                motorCurrent += maxAmpsPerMotor * MathF.Pow(mag, 2.2f);
            }
        }

        CurrentAmps = AvionicsIdleAmps + motorCurrent;

        if (infiniteBattery)
        {
            StateOfCharge = 1.0f;
        }
        else if (safeDt > 0f && quad.BatteryCapacityMah > 0f)
        {
            float mahDrawn = CurrentAmps * 1000f * (safeDt / 3600f);
            StateOfCharge = Math.Clamp(StateOfCharge - (mahDrawn / quad.BatteryCapacityMah), 0f, 1f);
        }

        float cellOcv = EvaluateCellOpenCircuitVoltage(StateOfCharge);
        OpenCircuitVoltage = cells * cellOcv;

        float rInt = MathF.Max(0f, quad.InternalResistanceOhm);
        float loadedVoltage = OpenCircuitVoltage - (CurrentAmps * rInt);
        Voltage = MathF.Max(cells * MinLoadedCellVoltage, loadedVoltage);
        CellVoltage = Voltage / cells;
        VoltageScale = ComputeVoltageScale(Voltage, cells);
        return VoltageScale;
    }

    public static float EvaluateCellOpenCircuitVoltage(float soc)
    {
        float s = Math.Clamp(soc, 0f, 1f);
        if (s >= 0.85f)
        {
            return Lerp(4.00f, FullCellVoltage, (s - 0.85f) / 0.15f);
        }

        if (s >= 0.50f)
        {
            return Lerp(3.82f, 4.00f, (s - 0.50f) / 0.35f);
        }

        if (s >= 0.20f)
        {
            return Lerp(3.68f, 3.82f, (s - 0.20f) / 0.30f);
        }

        if (s >= 0.10f)
        {
            return Lerp(LowCellVoltage, 3.68f, (s - 0.10f) / 0.10f);
        }

        return Lerp(CriticalCellVoltage, LowCellVoltage, s / 0.10f);
    }

    private static float ComputeVoltageScale(float loadedVoltage, int cells)
    {
        float nominalVoltage = cells * ReferenceNominalCellVoltage;
        return Math.Clamp(loadedVoltage / nominalVoltage, MinVoltageScale, MaxVoltageScale);
    }

    private static float Lerp(float a, float b, float t) => a + ((b - a) * t);
}
