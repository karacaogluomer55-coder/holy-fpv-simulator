using System.Numerics;
using HolyFpv.Core.Damage;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Presets;
using Xunit;

namespace HolyFpv.Core.Tests.Physics;

public sealed class DamageAndBatteryTests
{
    [Fact]
    public void BatteryModel_VoltageSagsUnderHighThrottle_AndRecoversAtIdle()
    {
        QuadParameters quad = DronePresetCatalog.Freestyle5In6S;
        var battery = new BatteryModel();
        battery.Reset(quad);

        float idleMotorsValue = 0.05f;
        float[] idleMotors = [idleMotorsValue, idleMotorsValue, idleMotorsValue, idleMotorsValue];
        float[] fullMotors = [1.0f, 1.0f, 1.0f, 1.0f];

        // Establish idle baseline
        float idleScale = battery.Update(idleMotors, quad, infiniteBattery: true, dt: 1f / 480f);
        float idleVoltage = battery.Voltage;
        float idleCurrent = battery.CurrentAmps;

        // Punch to 100% throttle for 0.5s (infiniteBattery=true keeps SoC=1.0 while still sagging)
        float saggedScale = 1f;
        for (int i = 0; i < 240; i++)
        {
            saggedScale = battery.Update(fullMotors, quad, infiniteBattery: true, dt: 1f / 480f);
        }

        float saggedVoltage = battery.Voltage;
        float punchCurrent = battery.CurrentAmps;

        Assert.Equal(1.0f, battery.StateOfCharge, precision: 4);
        Assert.True(punchCurrent > idleCurrent + 50f, $"Expected high punch current, idle={idleCurrent:F1}A, punch={punchCurrent:F1}A.");
        Assert.True(saggedVoltage < idleVoltage - 1.0f, $"Expected noticeable voltage sag under 100% throttle, idle={idleVoltage:F2}V, sagged={saggedVoltage:F2}V.");
        Assert.True(saggedScale < idleScale, $"Expected VoltageScale to drop under punch, idle={idleScale:F3}, sagged={saggedScale:F3}.");
        Assert.InRange(saggedScale, 0.65f, 1.05f);

        // Return to idle -> voltage recovers back to idle baseline
        for (int i = 0; i < 120; i++)
        {
            battery.Update(idleMotors, quad, infiniteBattery: true, dt: 1f / 480f);
        }

        float recoveredVoltage = battery.Voltage;
        Assert.True(
            MathF.Abs(recoveredVoltage - idleVoltage) < 0.1f,
            $"Expected voltage to recover at idle: idle={idleVoltage:F2}V, recovered={recoveredVoltage:F2}V.");
    }

    [Fact]
    public void BatteryModel_DepletesStateOfCharge_WhenInfiniteBatteryDisabled()
    {
        QuadParameters quad4S = DronePresetCatalog.Cinewhoop35In4S;
        var battery = new BatteryModel();
        battery.Reset(quad4S);

        Assert.Equal(16.8f, battery.OpenCircuitVoltage, precision: 2);

        float[] highMotors = [0.9f, 0.9f, 0.9f, 0.9f];
        for (int i = 0; i < 1000; i++)
        {
            battery.Update(highMotors, quad4S, infiniteBattery: false, dt: 0.05f);
        }

        Assert.True(battery.StateOfCharge < 0.95f, $"Expected SoC depletion, actual={battery.StateOfCharge:F4}");
        Assert.True(battery.OpenCircuitVoltage < 16.8f);
        Assert.InRange(battery.VoltageScale, 0.65f, 1.05f);
    }

    [Fact]
    public void BatteryModel_OpenCircuitCurve_Matches6SAnd4SLiPoVoltageMilestones()
    {
        // 6S: 25.2V full -> 21.0V low -> 19.8V critical
        Assert.Equal(25.2f, 6 * BatteryModel.EvaluateCellOpenCircuitVoltage(1.0f), precision: 2);
        Assert.Equal(21.0f, 6 * BatteryModel.EvaluateCellOpenCircuitVoltage(0.10f), precision: 2);
        Assert.Equal(19.8f, 6 * BatteryModel.EvaluateCellOpenCircuitVoltage(0.0f), precision: 2);

        // 4S: 16.8V full -> 14.0V low -> 13.2V critical
        Assert.Equal(16.8f, 4 * BatteryModel.EvaluateCellOpenCircuitVoltage(1.0f), precision: 2);
        Assert.Equal(14.0f, 4 * BatteryModel.EvaluateCellOpenCircuitVoltage(0.10f), precision: 2);
        Assert.Equal(13.2f, 4 * BatteryModel.EvaluateCellOpenCircuitVoltage(0.0f), precision: 2);
    }

    [Fact]
    public void DamageModel_HighImpulseNearFrontLeftArm_DegradesMotorZeroAndAddsVibration()
    {
        var damage = new DamageModel();
        var frontLeftHit = new Vector3(-0.10f, 0f, -0.10f);

        // Moderate-high impact (>= 4.5 N·s, < 12.0 N·s) bends FL prop (motor 0)
        damage.ApplyImpact(impulseNs: 7.5f, localHitPoint: frontLeftHit, damageEnabled: true);

        Assert.True(damage.PropBent[0]);
        Assert.False(damage.MotorBroken[0]);
        Assert.InRange(damage.MotorEfficiency[0], 0.65f, 0.85f);
        Assert.True(damage.VibrationLevel > 0f);

        // Other 3 arms remain healthy
        Assert.Equal(1.0f, damage.MotorEfficiency[1], precision: 4);
        Assert.Equal(1.0f, damage.MotorEfficiency[2], precision: 4);
        Assert.Equal(1.0f, damage.MotorEfficiency[3], precision: 4);
        Assert.False(damage.PropBent[1]);
        Assert.False(damage.PropBent[2]);
        Assert.False(damage.PropBent[3]);

        // Severe impact (>= 12.0 N·s) breaks motor 0 completely
        damage.ApplyImpact(impulseNs: 14.0f, localHitPoint: frontLeftHit, damageEnabled: true);

        Assert.True(damage.MotorBroken[0]);
        Assert.Equal(0f, damage.MotorEfficiency[0], precision: 4);

        // Reset restores all 4 motors to healthy
        damage.Reset();
        Assert.All(damage.MotorEfficiency, eff => Assert.Equal(1.0f, eff, precision: 4));
        Assert.All(damage.PropBent, bent => Assert.False(bent));
        Assert.All(damage.MotorBroken, broken => Assert.False(broken));
        Assert.Equal(0f, damage.VibrationLevel, precision: 4);
    }

    [Fact]
    public void UnbreakableMode_IgnoresHighImpulseDamage()
    {
        var damage = new DamageModel();
        var frontLeftHit = new Vector3(-0.10f, 0f, -0.10f);

        damage.ApplyImpact(impulseNs: 25.0f, localHitPoint: frontLeftHit, damageEnabled: false);

        Assert.All(damage.MotorEfficiency, eff => Assert.Equal(1.0f, eff, precision: 4));
        Assert.All(damage.PropBent, bent => Assert.False(bent));
        Assert.All(damage.MotorBroken, broken => Assert.False(broken));
        Assert.Equal(0f, damage.VibrationLevel, precision: 4);
    }
}
