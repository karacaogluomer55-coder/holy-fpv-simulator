using System.Numerics;

namespace HolyFpv.Core.Physics;

/// <summary>
/// Output of a physics step produced by <see cref="QuadPhysicsStepper"/>.
///
/// <see cref="WorldForce"/> (aliased by <see cref="ThrustAndAeroForceWorld"/>) contains net
/// non-gravity thrust + aerodynamic drag force in Newtons so a Godot <c>RigidBody3D</c> can apply
/// it directly while letting Godot apply gravity. <see cref="NetWorldForce"/> adds
/// <see cref="GravityForceWorld"/> for standalone simulation and equilibrium checks.
/// </summary>
public sealed record PhysicsStepOutput(
    Vector3 WorldForce,
    Vector3 GravityForceWorld,
    Vector3 NetWorldForce,
    Vector3 WorldTorque,
    Vector3 LocalTorque,
    FlightState UpdatedState,
    float CameraShakeIntensity,
    Vector3 WorldThrustForce = default,
    Vector3 WorldDragForce = default)
{
    public Vector3 ThrustAndAeroForceWorld => WorldForce;
}
