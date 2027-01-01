using System.Numerics;

namespace HolyFpv.Core.Race;

/// <summary>
/// Single source of truth for the 14-gate closed-loop Bando Factory + Open Yard course geometry.
/// Shared between unit tests and Godot's BandoFactory.tscn / RaceCourseManager.
///
/// World layout reference (right-handed Y-up, -Z forward):
/// - Main Bando Factory Hall: centered at (0, 0, -45), interior X in [-30, +30], Z in [-62.5, -27.5], Y in [0, 16]
///   (South bay Z=-27.5, North bay Z=-62.5, East/West portals at X=+/-30, 2nd-floor windows at Y~8m, roof skylight at (0, 16, -45))
/// - Cooling Silo / Chimney Tower: centered at (44, 0, -32), radius ~5m, height 38m
/// - Launchpad: centered at (0, 0.25, +20) facing -Z, 8m behind Gate 0 (Start/Finish Arch at (0, 2.5, +12))
/// </summary>
public static class BandoCourseData
{
    public const string CourseId = "bando_factory_loop";
    public const string DisplayName = "Bando Factory Loop";

    public const float StartFinishHalfWidth = 3.0f;
    public const float StartFinishHalfHeight = 2.25f;
    public const float StandardGateHalfWidth = 2.25f;
    public const float StandardGateHalfHeight = 1.75f;

    public static readonly Vector3 DefaultSpawnPosition = new(0f, 0.25f, 20f);
    public static readonly Quaternion DefaultSpawnOrientation = Quaternion.Identity;

    public static RaceCourse CreateDefaultCourse()
    {
        var gates = new GateDefinition[]
        {
            // Gate 0: Start/Finish Arch — Yard south straight, 8m in front of launchpad, facing -Z
            GateDefinition.FromYawPitch(
                0, new Vector3(0f, 2.5f, 12f),
                yawDeg: 0f, pitchDeg: 0f,
                StartFinishHalfWidth, StartFinishHalfHeight, isStartFinish: true),

            // Gate 1: Yard acceleration straight toward Factory South drive-in bay
            GateDefinition.FromYawPitch(
                1, new Vector3(0f, 3.0f, -8f),
                yawDeg: 0f, pitchDeg: 0f,
                StandardGateHalfWidth, StandardGateHalfHeight),

            // Gate 2: Factory South drive-in bay portal (Z = -27.5)
            GateDefinition.FromYawPitch(
                2, new Vector3(0f, 3.2f, -27.5f),
                yawDeg: 6f, pitchDeg: 3f,
                StandardGateHalfWidth, StandardGateHalfHeight),

            // Gate 3: Factory Hall interior west columns — climbing left-to-right arc
            GateDefinition.FromYawPitch(
                3, new Vector3(-4f, 5.2f, -47f),
                yawDeg: -24f, pitchDeg: 9f,
                StandardGateHalfWidth, StandardGateHalfHeight),

            // Gate 4: Factory Hall north-east upper level beneath collapsed roof skylight
            GateDefinition.FromYawPitch(
                4, new Vector3(12f, 8.2f, -56f),
                yawDeg: -91f, pitchDeg: 5f,
                StandardGateHalfWidth, StandardGateHalfHeight),

            // Gate 5: Factory Hall East 2nd-floor portal / window exit (X = +30, Z = -45, Y ~ 8m)
            GateDefinition.FromYawPitch(
                5, new Vector3(30f, 8.2f, -45f),
                yawDeg: -110f, pitchDeg: 3f,
                StandardGateHalfWidth, StandardGateHalfHeight),

            // Gate 6: Silo Tower north-east high approach (12.2m clear of silo center (44, -32))
            GateDefinition.FromYawPitch(
                6, new Vector3(51f, 10.5f, -42f),
                yawDeg: -126f, pitchDeg: 5f,
                StandardGateHalfWidth, StandardGateHalfHeight),

            // Gate 7: Silo Tower east high orbit (18.4m clear of silo center)
            GateDefinition.FromYawPitch(
                7, new Vector3(60f, 11.5f, -23f),
                yawDeg: -176f, pitchDeg: -5f,
                StandardGateHalfWidth, StandardGateHalfHeight),

            // Gate 8: Silo Tower south-east power dive toward Open Yard
            GateDefinition.FromYawPitch(
                8, new Vector3(53f, 7.0f, -2f),
                yawDeg: 159f, pitchDeg: -9f,
                StandardGateHalfWidth, StandardGateHalfHeight),

            // Gate 9: East Yard container alley entry
            GateDefinition.FromYawPitch(
                9, new Vector3(44f, 4.2f, 19f),
                yawDeg: 149f, pitchDeg: -4f,
                StandardGateHalfWidth, StandardGateHalfHeight),

            // Gate 10: South-East Yard stacked shipping containers
            GateDefinition.FromYawPitch(
                10, new Vector3(30f, 3.6f, 37f),
                yawDeg: 133f, pitchDeg: 0f,
                StandardGateHalfWidth, StandardGateHalfHeight),

            // Gate 11: South Yard pipe & container high-speed sweeper
            GateDefinition.FromYawPitch(
                11, new Vector3(12f, 4.0f, 49f),
                yawDeg: 102f, pitchDeg: 0f,
                StandardGateHalfWidth, StandardGateHalfHeight),

            // Gate 12: South-West Yard turnaround bend
            GateDefinition.FromYawPitch(
                12, new Vector3(-7f, 3.5f, 46f),
                yawDeg: 46f, pitchDeg: -2f,
                StandardGateHalfWidth, StandardGateHalfHeight),

            // Gate 13: Final Yard approach straight lining up cleanly with Start/Finish Arch (20.6m to Gate 0)
            GateDefinition.FromYawPitch(
                13, new Vector3(-10f, 2.8f, 30f),
                yawDeg: -9f, pitchDeg: -2f,
                StandardGateHalfWidth, StandardGateHalfHeight),
        };

        return new RaceCourse(
            CourseId: CourseId,
            DisplayName: DisplayName,
            SpawnPosition: DefaultSpawnPosition,
            SpawnOrientation: DefaultSpawnOrientation,
            Gates: gates);
    }
}
