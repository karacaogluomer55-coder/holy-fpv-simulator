using System.Numerics;

namespace HolyFpv.Core.Physics;

/// <summary>
/// Complete kinematic, propulsion, electrical, arming, and damage state snapshot for a quadcopter.
/// </summary>
public sealed record FlightState
{
    public Vector3 Position { get; init; } = Vector3.Zero;
    public Vector3 LinearVelocity { get; init; } = Vector3.Zero;
    public Quaternion Orientation { get; init; } = Quaternion.Identity;
    public Vector3 AngularVelocityLocal { get; init; } = Vector3.Zero;

    public float[] MotorRpms { get; init; } = new float[4];
    public float[] MotorNormalized { get; init; } = new float[4];

    public float BatteryVoltage { get; init; }
    public float CellVoltage { get; init; }
    public float CurrentAmps { get; init; }
    public float BatteryPercent { get; init; } = 100f;

    public float PropwashLevel { get; init; }
    public bool IsArmed { get; init; }
    public bool IsTurtleActive { get; init; }
    public string? PreArmBlockedReason { get; init; }
    public FlightMode FlightMode { get; init; } = FlightMode.Acro;
    public bool AirmodeEnabled { get; init; } = true;

    public float[] MotorEfficiency { get; init; } = [1f, 1f, 1f, 1f];
    public bool[] PropBent { get; init; } = new bool[4];
    public bool[] MotorBroken { get; init; } = new bool[4];
    public float VibrationLevel { get; init; }

    public float GroundEffectFactor { get; init; } = 1.0f;
    public Vector3 AmbientWindWorld { get; init; } = Vector3.Zero;
}
