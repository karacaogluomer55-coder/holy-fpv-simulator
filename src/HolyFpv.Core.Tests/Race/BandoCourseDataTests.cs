using System.Numerics;
using HolyFpv.Core.Race;
using Xunit;

namespace HolyFpv.Core.Tests.Race;

public sealed class BandoCourseDataTests
{
    [Fact]
    public void BandoCourseData_Has14Gates_ClosedLoopSpacingAndLaunchpadAlignment()
    {
        RaceCourse course = BandoCourseData.CreateDefaultCourse();

        Assert.Equal(BandoCourseData.CourseId, course.CourseId);
        Assert.Equal("bando_factory_loop", course.CourseId);
        Assert.False(string.IsNullOrWhiteSpace(course.DisplayName));
        Assert.Equal(14, course.Gates.Count);

        // Gate 0 is the Start/Finish arch at (0, 2.5, +12) facing -Z
        GateDefinition gate0 = course.Gates[0];
        Assert.Equal(0, gate0.Index);
        Assert.True(gate0.IsStartFinish);
        Assert.Equal(0f, gate0.Center.X, precision: 3);
        Assert.Equal(2.5f, gate0.Center.Y, precision: 3);
        Assert.Equal(12f, gate0.Center.Z, precision: 3);
        Assert.True(Vector3.Dot(gate0.Forward, -Vector3.UnitZ) > 0.999f);
        Assert.Equal(3.0f, gate0.HalfWidth, precision: 3);
        Assert.Equal(2.25f, gate0.HalfHeight, precision: 3);

        // Launchpad at (0, 0.25, +20), 8m behind Gate 0, facing -Z
        Assert.Equal(0f, course.SpawnPosition.X, precision: 3);
        Assert.Equal(0.25f, course.SpawnPosition.Y, precision: 3);
        Assert.Equal(20f, course.SpawnPosition.Z, precision: 3);

        Vector3 spawnForward = Vector3.Transform(-Vector3.UnitZ, course.SpawnOrientation);
        Assert.True(Vector3.Dot(spawnForward, gate0.Forward) > 0.999f);

        Vector3 spawnToGate0 = gate0.Center - course.SpawnPosition;
        float forwardDistance = Vector3.Dot(spawnToGate0, gate0.Forward);
        float lateralOffset = MathF.Abs(Vector3.Dot(spawnToGate0, gate0.Right));
        Assert.Equal(8.0f, forwardDistance, precision: 3);
        Assert.Equal(0.0f, lateralOffset, precision: 3);

        // Cooling Silo Tower center (44, 0, -32) with ~5m radius: no gate should intersect it.
        var siloCenterXz = new Vector2(44f, -32f);

        for (int i = 0; i < course.Gates.Count; i++)
        {
            GateDefinition gate = course.Gates[i];
            Assert.Equal(i, gate.Index);
            Assert.Equal(i == 0, gate.IsStartFinish);

            // Height clearance >= 2.2m above ground Y=0 and bottom edge above ground
            Assert.True(gate.Center.Y >= 2.2f, $"Gate {i} height {gate.Center.Y} is below 2.2m.");
            Assert.True(gate.Center.Y - gate.HalfHeight >= 0.2f, $"Gate {i} bottom edge clips ground.");

            // Unit orthogonal right-handed basis (Forward x Up = Right)
            Assert.Equal(1f, gate.Forward.Length(), precision: 4);
            Assert.Equal(1f, gate.Right.Length(), precision: 4);
            Assert.Equal(1f, gate.Up.Length(), precision: 4);
            Assert.Equal(0f, Vector3.Dot(gate.Forward, gate.Right), precision: 4);
            Assert.Equal(0f, Vector3.Dot(gate.Forward, gate.Up), precision: 4);
            Assert.Equal(0f, Vector3.Dot(gate.Right, gate.Up), precision: 4);
            Assert.True(Vector3.Dot(Vector3.Cross(gate.Forward, gate.Up), gate.Right) > 0.999f);

            // Clear of Silo Tower cylinder (radius 5m + gate half-width margin)
            float distToSilo = Vector2.Distance(new Vector2(gate.Center.X, gate.Center.Z), siloCenterXz);
            Assert.True(distToSilo >= 9.0f, $"Gate {i} is too close to Silo Tower ({distToSilo:F2}m).");

            // Consecutive gate spacing in [12m, 65m]
            GateDefinition next = course.Gates[(i + 1) % course.Gates.Count];
            float spacing = Vector3.Distance(gate.Center, next.Center);
            Assert.InRange(spacing, 12f, 65f);

            // Gate forward aligns generally with the closed loop tangent (no reverse-facing gates)
            Vector3 toNext = Vector3.Normalize(next.Center - gate.Center);
            Assert.True(
                Vector3.Dot(gate.Forward, toNext) > 0.25f,
                $"Gate {i} forward does not align cleanly toward Gate {next.Index} (dot={Vector3.Dot(gate.Forward, toNext):F2}).");
        }

        // Gate 13 -> Gate 0 closes cleanly within 45m
        float closingSpacing = Vector3.Distance(course.Gates[13].Center, course.Gates[0].Center);
        Assert.InRange(closingSpacing, 12f, 45f);
    }
}
