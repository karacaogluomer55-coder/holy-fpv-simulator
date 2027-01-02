using System.Numerics;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Presets;

namespace HolyFpv.Core.Components;

/// <summary>
/// Derives physically consistent quadcopter performance summaries and <see cref="QuadParameters"/>
/// from any 6-component <see cref="DroneBuildSpec"/>.
/// </summary>
public static class DroneBuildAssembler
{
    private const float StandardGravityMps2 = 9.81f;
    private const float ReferenceMotorThrustN = 11.5f;
    private const float NominalCellVoltageV = 3.7f;
    private const float UsableBatteryFraction = 0.80f;

    public static DroneBuildSummary ComputeBuildSummary(DroneBuildSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        DroneFrameSpec frame = DroneComponentCatalog.GetFrame(spec.FrameId);
        FcEscStackSpec stack = DroneComponentCatalog.GetStack(spec.StackId);
        MotorSpec motor = DroneComponentCatalog.GetMotor(spec.MotorId);
        PropellerSpec prop = DroneComponentCatalog.GetPropeller(spec.PropId);
        BatterySpec battery = DroneComponentCatalog.GetBattery(spec.BatteryId);
        CameraVtxSpec camVtx = DroneComponentCatalog.GetCameraVtx(spec.CameraVtxId);

        float totalMassKg = ComputeTotalMassKg(frame, stack, motor, prop, battery, camVtx);
        float maxThrustPerMotorN = ComputeMaxThrustPerMotorN(frame, motor, prop, battery);
        float totalThrustN = 4f * maxThrustPerMotorN;
        float twr = totalMassKg > 1e-4f
            ? totalThrustN / (totalMassKg * StandardGravityMps2)
            : 0f;

        float hoverThrottleFrac = twr > 0.01f
            ? Math.Clamp(MathF.Sqrt(1f / twr), 0.05f, 0.99f)
            : 1.0f;

        float estimatedFlightMinutes = EstimateFlightMinutes(frame, prop, battery, totalMassKg);
        string? warning = BuildCompatibilityWarning(frame, stack, motor, prop, battery, twr);

        return new DroneBuildSummary
        {
            TotalMassKg = totalMassKg,
            TotalThrustN = totalThrustN,
            MaxThrustPerMotorN = maxThrustPerMotorN,
            ThrustToWeightRatio = twr,
            EstimatedHoverThrottlePercent = hoverThrottleFrac * 100f,
            EstimatedFlightMinutes = estimatedFlightMinutes,
            CompatibilityWarning = warning,
        };
    }

    public static QuadParameters ApplyBuildToQuad(QuadParameters baseQuad, DroneBuildSpec spec)
    {
        ArgumentNullException.ThrowIfNull(baseQuad);
        ArgumentNullException.ThrowIfNull(spec);

        DroneFrameSpec frame = DroneComponentCatalog.GetFrame(spec.FrameId);
        FcEscStackSpec stack = DroneComponentCatalog.GetStack(spec.StackId);
        MotorSpec motor = DroneComponentCatalog.GetMotor(spec.MotorId);
        PropellerSpec prop = DroneComponentCatalog.GetPropeller(spec.PropId);
        BatterySpec battery = DroneComponentCatalog.GetBattery(spec.BatteryId);
        CameraVtxSpec camVtx = DroneComponentCatalog.GetCameraVtx(spec.CameraVtxId);

        float totalMassKg = ComputeTotalMassKg(frame, stack, motor, prop, battery, camVtx);
        Vector3 inertiaDiag = ComputeInertiaDiag(frame, stack, motor, prop, battery, camVtx);
        float maxThrustPerMotorN = ComputeMaxThrustPerMotorN(frame, motor, prop, battery);

        float motorTauUp = Math.Clamp(motor.TauUpSec * stack.MotorResponseScale, 0.010f, 0.060f);
        float motorTauDown = Math.Clamp(motor.TauDownSec * stack.MotorResponseScale, 0.015f, 0.080f);
        float yawTorqueCoeff = Math.Clamp(motor.YawTorqueCoeff * prop.TorqueMultiplier, 0.008f, 0.040f);

        float payloadDragScale = camVtx.HasActionCam ? 1.08f : 1.00f;
        Vector3 dragCoeff = frame.DragCoeffBody * prop.DragMultiplier * payloadDragScale;

        float basePropwash = frame.IsDucted ? 0.36f : 0.32f;
        float propwashIntensity = Math.Clamp(basePropwash * prop.PropwashMultiplier, 0.15f, 0.70f);

        // Apply FC stack D-term cutoff & subtle PID authority scaling while preserving user base gains structure
        float auth = Math.Clamp(stack.PidAuthorityScale, 0.80f, 1.25f);
        PidGains updatedPid = baseQuad.PidGains with
        {
            Roll = new PidAxisGains(
                baseQuad.PidGains.Roll.P * auth,
                baseQuad.PidGains.Roll.I,
                baseQuad.PidGains.Roll.D * auth),
            Pitch = new PidAxisGains(
                baseQuad.PidGains.Pitch.P * auth,
                baseQuad.PidGains.Pitch.I,
                baseQuad.PidGains.Pitch.D * auth),
            Yaw = new PidAxisGains(
                baseQuad.PidGains.Yaw.P * auth,
                baseQuad.PidGains.Yaw.I,
                baseQuad.PidGains.Yaw.D),
            DTermCutoffHz = stack.DTermCutoffHz,
        };

        return baseQuad with
        {
            BuildSpec = spec,
            MassKg = totalMassKg,
            InertiaDiag = inertiaDiag,
            ArmLengthM = frame.ArmLengthM,
            MaxThrustPerMotorN = maxThrustPerMotorN,
            MotorTauUpSec = motorTauUp,
            MotorTauDownSec = motorTauDown,
            YawTorqueCoeff = yawTorqueCoeff,
            DragCoeffBody = dragCoeff,
            PropwashIntensity = propwashIntensity,
            CellCount = battery.CellCount,
            BatteryCapacityMah = battery.CapacityMah,
            InternalResistanceOhm = battery.InternalResistanceOhm,
            PidGains = updatedPid,
            MotorKv = motor.Kv,
            PropDiameterInches = prop.DiameterInches,
        };
    }

    private static float ComputeTotalMassKg(
        DroneFrameSpec frame,
        FcEscStackSpec stack,
        MotorSpec motor,
        PropellerSpec prop,
        BatterySpec battery,
        CameraVtxSpec camVtx)
    {
        return frame.MassKg
            + stack.MassKg
            + (4f * motor.MassPerMotorKg)
            + prop.SetMassKg
            + battery.MassKg
            + camVtx.MassKg;
    }

    private static float ComputeMaxThrustPerMotorN(
        DroneFrameSpec frame,
        MotorSpec motor,
        PropellerSpec prop,
        BatterySpec battery)
    {
        float effectiveRpm = battery.CellCount >= 6 ? motor.MaxRpm6S : motor.MaxRpm4S;
        float rpmRatio = MathF.Max(0.25f, effectiveRpm / MathF.Max(1f, motor.MaxRpm6S));
        float voltageFactor = MathF.Pow(rpmRatio, 1.35f);
        float ductFactor = frame.IsDucted ? 1.06f : 1.00f;
        float dischargeFactor = Math.Clamp(0.92f + (battery.DischargeRatingC / 1500f), 0.90f, 1.04f);

        // Penalize severely mismatched tiny motors trying to spin huge props (torque saturation)
        float overloadPenalty = 1.0f;
        if (motor.Kv >= 3000 && prop.DiameterInches >= 5.0f)
        {
            overloadPenalty = 0.65f;
        }

        float thrustN = ReferenceMotorThrustN
            * motor.BaseThrustScale
            * prop.ThrustMultiplier
            * voltageFactor
            * ductFactor
            * dischargeFactor
            * overloadPenalty;

        return Math.Clamp(thrustN, 1.2f, 22.0f);
    }

    private static Vector3 ComputeInertiaDiag(
        DroneFrameSpec frame,
        FcEscStackSpec stack,
        MotorSpec motor,
        PropellerSpec prop,
        BatterySpec battery,
        CameraVtxSpec camVtx)
    {
        // Body axes: X = Pitch, Y = Yaw, Z = Roll (right-handed Y-up)
        float a = frame.ArmLengthM * 0.70710678f;
        float a2 = a * a;
        float motorY = frame.MotorMountY + (motor.PropSeatHeightM * 0.5f);
        float motorY2 = motorY * motorY;

        // 4 corner motor + prop masses
        float cornerMass = motor.MassPerMotorKg + (prop.SetMassKg * 0.25f);
        float ixx = 4f * cornerMass * (a2 + motorY2);
        float izz = 4f * cornerMass * (a2 + motorY2);
        float iyy = 4f * cornerMass * (2f * a2);

        // Frame structure (center plates + 4 diagonal arms + ducts if present)
        float frameRadius = frame.ArmLengthM * (frame.IsDucted ? 0.68f : 0.55f);
        float r2 = frameRadius * frameRadius;
        ixx += frame.MassKg * (r2 * 0.45f);
        izz += frame.MassKg * (r2 * 0.40f);
        iyy += frame.MassKg * (r2 * 0.85f);

        // FC + ESC stack centered at origin
        float stackW = stack.MountSizeMm * 0.001f;
        float stackH = 0.016f;
        float stackY = frame.StackMountY + (stackH * 0.5f);
        ixx += stack.MassKg * (((stackW * stackW + stackH * stackH) / 12f) + (stackY * stackY));
        izz += stack.MassKg * (((stackW * stackW + stackH * stackH) / 12f) + (stackY * stackY));
        iyy += stack.MassKg * ((stackW * stackW) / 6f);

        // Battery pack (mounted on BatteryMountY)
        float batLen = 0.052f + Math.Clamp(battery.CapacityMah / 2600f, 0.25f, 1.2f) * 0.044f;
        float batWid = 0.034f;
        float batHgt = battery.CellCount >= 6 ? 0.030f : 0.022f;
        float batY = frame.BatteryMountY + (batHgt * 0.5f);
        float batZ = 0.010f;
        ixx += battery.MassKg * (((batHgt * batHgt + batLen * batLen) / 12f) + (batY * batY) + (batZ * batZ));
        izz += battery.MassKg * (((batHgt * batHgt + batWid * batWid) / 12f) + (batY * batY));
        iyy += battery.MassKg * (((batWid * batWid + batLen * batLen) / 12f) + (batZ * batZ));

        // Camera & VTX (front camera + rear VTX + optional top action cam)
        float frontMass = camVtx.HasActionCam ? camVtx.MassKg * 0.72f : camVtx.MassKg * 0.50f;
        float rearMass = camVtx.MassKg - frontMass;
        float frontY = camVtx.HasActionCam ? frame.BatteryMountY + 0.020f : frame.CameraMountY;
        float frontZ = frame.CameraMountZ * (camVtx.HasActionCam ? 0.75f : 1.0f);
        float rearY = frame.VtxMountY;
        float rearZ = frame.VtxMountZ;

        ixx += frontMass * ((frontZ * frontZ) + (frontY * frontY))
            + rearMass * ((rearZ * rearZ) + (rearY * rearY));
        izz += frontMass * ((frontY * frontY) + 0.0002f)
            + rearMass * ((rearY * rearY) + 0.00015f);
        iyy += frontMass * (frontZ * frontZ + 0.0002f)
            + rearMass * (rearZ * rearZ + 0.00015f);

        return new Vector3(
            Math.Clamp(ixx, 0.0004f, 0.030f),
            Math.Clamp(iyy, 0.0007f, 0.050f),
            Math.Clamp(izz, 0.0004f, 0.030f));
    }

    private static float EstimateFlightMinutes(
        DroneFrameSpec frame,
        PropellerSpec prop,
        BatterySpec battery,
        float totalMassKg)
    {
        float usableWh = (battery.CapacityMah / 1000f)
            * (battery.CellCount * NominalCellVoltageV)
            * UsableBatteryFraction;

        float diskRatio = MathF.Max(0.35f, prop.DiameterInches / 5.1f);
        float ductDragFactor = frame.IsDucted ? 1.12f : 1.00f;
        float hoverWatts = 240f
            * MathF.Pow(MathF.Max(0.05f, totalMassKg), 1.5f)
            / diskRatio
            * ductDragFactor
            * prop.DragMultiplier;

        float flightProfileFactor = prop.DiameterInches >= 6.5f ? 1.75f : 2.00f;
        float avgWatts = MathF.Max(15f, hoverWatts * flightProfileFactor);

        return Math.Clamp((usableWh / avgWatts) * 60f, 1.0f, 45.0f);
    }

    private static string? BuildCompatibilityWarning(
        DroneFrameSpec frame,
        FcEscStackSpec stack,
        MotorSpec motor,
        PropellerSpec prop,
        BatterySpec battery,
        float twr)
    {
        var warnings = new List<string>(3);

        if (prop.DiameterInches > frame.RecommendedMaxPropInches + 0.15f)
        {
            warnings.Add(
                $"Propeller ({prop.DiameterInches:0.0}\") exceeds {frame.ShortName} clearance ({frame.RecommendedMaxPropInches:0.1}\" max).");
        }

        if (motor.Kv >= 3000 && battery.CellCount >= 6)
        {
            warnings.Add(
                $"High-KV 4S motor ({motor.StatorLabel} {motor.Kv}KV) on {battery.CellCount}S pack risks over-RPM burnout.");
        }

        if (motor.Kv >= 3000 && prop.DiameterInches >= 5.0f)
        {
            warnings.Add(
                $"Micro motor ({motor.StatorLabel}) is overloaded by {prop.DiameterInches:0.1}\" propellers.");
        }

        if (battery.DischargeRatingC < 30 && motor.Kv >= 2200)
        {
            warnings.Add(
                $"Low-C Li-Ion pack ({battery.DischargeRatingC}C) will sag severely under {motor.Kv}KV race motors.");
        }

        if (stack.EscCurrentRatingA <= 40 && prop.DiameterInches >= 6.5f)
        {
            warnings.Add(
                $"{stack.EscCurrentRatingA}A micro ESC is undersized for {prop.DiameterInches:0.0}\" heavy propellers.");
        }

        if (twr < 2.0f)
        {
            warnings.Add($"Low thrust-to-weight ratio ({twr:0.1}:1) — build may struggle to hover.");
        }

        return warnings.Count > 0 ? string.Join(" | ", warnings) : null;
    }
}
