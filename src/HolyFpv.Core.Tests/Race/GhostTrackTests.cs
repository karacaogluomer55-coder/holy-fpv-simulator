using System.Numerics;
using HolyFpv.Core.Race;
using Xunit;

namespace HolyFpv.Core.Tests.Race;

public sealed class GhostTrackTests : IDisposable
{
    private readonly string _tempDir;

    public GhostTrackTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "holy-fpv-ghost-tests-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void GhostTrack_RecordsAt30Hz_InterpolatesSmoothly_AndRoundTripsJson()
    {
        var course = BandoCourseData.CreateDefaultCourse();
        var session = new RaceSession();
        session.Start(course, RaceFormat.ThreeLapRace, "freestyle_5in_6s", isStockRanked: true, countdownSec: 0f);

        // Simulate 1.0 second of flight at 240 Hz moving along -Z while smoothly yawing 90 degrees.
        const int steps = 240;
        const float dt = 1f / 240f;
        Vector3 prevPos = new(0f, 3f, 20f);
        for (int i = 1; i <= steps; i++)
        {
            float t = i * dt;
            Vector3 currPos = new(0f, 3f, 20f - 20f * t);
            Quaternion orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI * 0.5f * t);
            session.Update(prevPos, currPos, orientation, dt);
            prevPos = currPos;
        }

        GhostTrack? recorded = session.ActiveRecording;
        Assert.NotNull(recorded);
        Assert.Equal(1f / 30f, recorded!.SampleIntervalSec, precision: 5);
        // 1.0 second at 30 Hz should yield ~30-31 samples (t=0 plus 30 intervals).
        Assert.InRange(recorded.Samples.Count, 29, 32);

        // Midpoint interpolation check at t = 0.5s: position should be (0, 3, 10), yaw = 45 degrees.
        (Vector3 midPos, Quaternion midRot) = recorded.SampleAt(0.5f);
        Assert.Equal(0f, midPos.X, precision: 2);
        Assert.Equal(3f, midPos.Y, precision: 2);
        Assert.Equal(10f, midPos.Z, precision: 1);

        Quaternion expectedMidRot = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI * 0.25f);
        Assert.True(MathF.Abs(Quaternion.Dot(midRot, expectedMidRot)) > 0.999f);

        // Clamping at start and past end.
        (Vector3 startPos, _) = recorded.SampleAt(-5f);
        Assert.Equal(recorded.Samples[0].Position, startPos);

        (Vector3 endPos, _) = recorded.SampleAt(99f);
        Assert.Equal(recorded.Samples[^1].Position, endPos);

        // Shortest-path slerp with opposite-hemisphere quaternion (-q represents same rotation).
        var slerpTrack = new GhostTrack
        {
            CourseId = course.CourseId,
            DronePresetId = "freestyle_5in_6s",
            Format = RaceFormat.RollingHotlap,
            TotalTimeSec = 1f,
            SampleIntervalSec = 1f / 30f,
            Samples =
            [
                new GhostSample(0f, Vector3.Zero, Quaternion.Identity),
                new GhostSample(1f, new Vector3(10f, 0f, 0f), Quaternion.Negate(Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.2f))),
            ],
        };
        (Vector3 slerpPos, Quaternion slerpRot) = slerpTrack.SampleAt(0.5f);
        Assert.Equal(5f, slerpPos.X, precision: 4);
        Quaternion expectedHalf = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.1f);
        Assert.True(MathF.Abs(Quaternion.Dot(slerpRot, expectedHalf)) > 0.9999f);

        // Empty track returns safe identity pose without throwing.
        var emptyTrack = new GhostTrack();
        (Vector3 emptyPos, Quaternion emptyRot) = emptyTrack.SampleAt(0.5f);
        Assert.Equal(Vector3.Zero, emptyPos);
        Assert.Equal(Quaternion.Identity, emptyRot);

        // Round-trip through RaceRecordStore JSON on disk.
        var store = new RaceRecordStore(_tempDir);
        recorded.TotalTimeSec = 1.0f;
        store.SaveGhost(recorded);

        GhostTrack? loaded = store.LoadGhost(course.CourseId, "freestyle_5in_6s", RaceFormat.ThreeLapRace);
        Assert.NotNull(loaded);
        Assert.Equal(recorded.CourseId, loaded!.CourseId);
        Assert.Equal(recorded.DronePresetId, loaded.DronePresetId);
        Assert.Equal(recorded.Format, loaded.Format);
        Assert.Equal(recorded.TotalTimeSec, loaded.TotalTimeSec, precision: 4);
        Assert.Equal(recorded.SampleIntervalSec, loaded.SampleIntervalSec, precision: 5);
        Assert.Equal(recorded.Samples.Count, loaded.Samples.Count);

        for (int i = 0; i < recorded.Samples.Count; i++)
        {
            Assert.Equal(recorded.Samples[i].TimeSec, loaded.Samples[i].TimeSec, precision: 4);
            Assert.Equal(recorded.Samples[i].Position.X, loaded.Samples[i].Position.X, precision: 4);
            Assert.Equal(recorded.Samples[i].Position.Y, loaded.Samples[i].Position.Y, precision: 4);
            Assert.Equal(recorded.Samples[i].Position.Z, loaded.Samples[i].Position.Z, precision: 4);
            Assert.Equal(recorded.Samples[i].Orientation.X, loaded.Samples[i].Orientation.X, precision: 4);
            Assert.Equal(recorded.Samples[i].Orientation.Y, loaded.Samples[i].Orientation.Y, precision: 4);
            Assert.Equal(recorded.Samples[i].Orientation.Z, loaded.Samples[i].Orientation.Z, precision: 4);
            Assert.Equal(recorded.Samples[i].Orientation.W, loaded.Samples[i].Orientation.W, precision: 4);
        }
    }

    [Fact]
    public void TypeCorruptedGhostJson_FromJsonAndLoadGhost_ReturnNullWithoutThrowing()
    {
        string[] malformedPayloads =
        [
            """{"CourseId":"bando_factory_loop","DronePresetId":"freestyle_5in_6s","Format":"ThreeLapRace","TotalTimeSec":1.0,"SampleIntervalSec":0.0333,"Samples":[{"TimeSec":0.0,"Position":{"x":"bad","y":1,"z":2},"Orientation":{"x":0,"y":0,"z":0,"w":1}}]}""",
            """{"CourseId":"bando_factory_loop","DronePresetId":"freestyle_5in_6s","Format":"ThreeLapRace","TotalTimeSec":1.0,"SampleIntervalSec":0.0333,"Samples":[{"TimeSec":0.0,"Position":{"x":null,"y":1,"z":2},"Orientation":{"x":0,"y":0,"z":0,"w":1}}]}""",
            """{"CourseId":"bando_factory_loop","DronePresetId":"freestyle_5in_6s","Format":"ThreeLapRace","TotalTimeSec":1.0,"SampleIntervalSec":0.0333,"Samples":[{"TimeSec":0.0,"Position":{"x":0,"y":1,"z":2},"Orientation":{"x":0,"y":true,"z":0,"w":1}}]}""",
            """{"CourseId":"bando_factory_loop","DronePresetId":"freestyle_5in_6s","Format":"ThreeLapRace","TotalTimeSec":1.0,"SampleIntervalSec":0.0333,"Samples":[{"TimeSec":0.0,"Position":{"x":0,"y":1,"z":2},"Orientation":{"x":0,"y":0,"z":0,"w":[]}}]}""",
            """{"CourseId":"bando_factory_loop","DronePresetId":"freestyle_5in_6s","Format":"ThreeLapRace","TotalTimeSec":1.0,"SampleIntervalSec":0.0333,"Samples":[{"TimeSec":0.0,"Position":{"x":1e39,"y":1,"z":2},"Orientation":{"x":0,"y":0,"z":0,"w":1}}]}""",
        ];

        var store = new RaceRecordStore(_tempDir);
        Directory.CreateDirectory(_tempDir);
        string ghostPath = Path.Combine(_tempDir, "ghost_bando_factory_loop_freestyle_5in_6s_threelaprace.json");

        foreach (string payload in malformedPayloads)
        {
            Assert.Null(GhostTrack.FromJson(payload));

            File.WriteAllText(ghostPath, payload);
            Assert.Null(store.LoadGhost("bando_factory_loop", "freestyle_5in_6s", RaceFormat.ThreeLapRace));
        }
    }
}
