using System.Numerics;
using HolyFpv.Core.Builder;
using HolyFpv.Core.Race;
using Xunit;

namespace HolyFpv.Core.Tests.Builder;

public sealed class TrackBuilderCoreTests : IDisposable
{
    private readonly string _tempDir;

    public TrackBuilderCoreTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "holy-fpv-track-tests-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public void Enums_ContainExactSpecifiedMembers()
    {
        Assert.Equal(12, Enum.GetValues<TrackObjectType>().Length);
        Assert.Equal(9, Enum.GetValues<TrackMaterialId>().Length);
        Assert.Equal(5, Enum.GetValues<GroundTextureId>().Length);

        // Verify all required enum names exist.
        Assert.Contains(TrackObjectType.RaceGate, Enum.GetValues<TrackObjectType>());
        Assert.Contains(TrackObjectType.StartFinishArch, Enum.GetValues<TrackObjectType>());
        Assert.Contains(TrackObjectType.DiveGate, Enum.GetValues<TrackObjectType>());
        Assert.Contains(TrackObjectType.SlalomFlag, Enum.GetValues<TrackObjectType>());
        Assert.Contains(TrackObjectType.ConcreteBlock, Enum.GetValues<TrackObjectType>());
        Assert.Contains(TrackObjectType.ShippingContainer, Enum.GetValues<TrackObjectType>());
        Assert.Contains(TrackObjectType.PipeTunnel, Enum.GetValues<TrackObjectType>());
        Assert.Contains(TrackObjectType.FreestyleRamp, Enum.GetValues<TrackObjectType>());
        Assert.Contains(TrackObjectType.ScaffoldingTower, Enum.GetValues<TrackObjectType>());
        Assert.Contains(TrackObjectType.NeonRing, Enum.GetValues<TrackObjectType>());
        Assert.Contains(TrackObjectType.TireBarrier, Enum.GetValues<TrackObjectType>());
        Assert.Contains(TrackObjectType.FloodlightPole, Enum.GetValues<TrackObjectType>());

        Assert.Contains(TrackMaterialId.Default, Enum.GetValues<TrackMaterialId>());
        Assert.Contains(TrackMaterialId.WeatheredConcrete, Enum.GetValues<TrackMaterialId>());
        Assert.Contains(TrackMaterialId.RustedSteel, Enum.GetValues<TrackMaterialId>());
        Assert.Contains(TrackMaterialId.CarbonFiber, Enum.GetValues<TrackMaterialId>());
        Assert.Contains(TrackMaterialId.WoodCrate, Enum.GetValues<TrackMaterialId>());
        Assert.Contains(TrackMaterialId.MirrorMetal, Enum.GetValues<TrackMaterialId>());
        Assert.Contains(TrackMaterialId.NeonCyan, Enum.GetValues<TrackMaterialId>());
        Assert.Contains(TrackMaterialId.NeonOrange, Enum.GetValues<TrackMaterialId>());
        Assert.Contains(TrackMaterialId.NeonRed, Enum.GetValues<TrackMaterialId>());

        Assert.Contains(GroundTextureId.StadiumTurf, Enum.GetValues<GroundTextureId>());
        Assert.Contains(GroundTextureId.WetAsphalt, Enum.GetValues<GroundTextureId>());
        Assert.Contains(GroundTextureId.IndustrialConcrete, Enum.GetValues<GroundTextureId>());
        Assert.Contains(GroundTextureId.DirtTrack, Enum.GetValues<GroundTextureId>());
        Assert.Contains(GroundTextureId.DarkNeonGrid, Enum.GetValues<GroundTextureId>());
    }

    [Fact]
    public void BuildRaceCourse_WithFewerThanTwoGates_ReturnsCleanErrorResult()
    {
        var emptyTrack = new CustomTrackDefinition("t_empty", "Empty");
        TrackCourseBuildResult emptyResult = emptyTrack.BuildRaceCourse();
        Assert.False(emptyResult.Success);
        Assert.Null(emptyResult.Course);
        Assert.Equal("PLACE AT LEAST 2 GATES TO RACE", emptyResult.ErrorMessage);

        var oneGateAndObstacles = new CustomTrackDefinition(
            "t_one_gate",
            "One Gate",
            GroundTextureId.StadiumTurf,
            [
                new PlacedTrackObject("g1", TrackObjectType.StartFinishArch, new Vector3(0f, 2.5f, 0f), 0f, 0f),
                new PlacedTrackObject("o1", TrackObjectType.ConcreteBlock, new Vector3(10f, 1f, 0f), 0f, 0f),
                new PlacedTrackObject("o2", TrackObjectType.ShippingContainer, new Vector3(-10f, 1.5f, 0f), 0f, 0f),
                new PlacedTrackObject("o3", TrackObjectType.SlalomFlag, new Vector3(5f, 2f, -5f), 0f, 0f),
                new PlacedTrackObject("o4", TrackObjectType.FloodlightPole, new Vector3(20f, 0f, 20f), 0f, 0f),
            ]);

        TrackCourseBuildResult oneGateResult = oneGateAndObstacles.BuildRaceCourse();
        Assert.False(oneGateResult.Success);
        Assert.Null(oneGateResult.Course);
        Assert.Equal("PLACE AT LEAST 2 GATES TO RACE", oneGateResult.ErrorMessage);
    }

    [Fact]
    public void BuildRaceCourse_OrdersStartFinishArchFirst_AndSortsRemainingByGateOrderOrPlacement()
    {
        var track = new CustomTrackDefinition(
            "ordered_track",
            "Ordered Track",
            GroundTextureId.WetAsphalt,
            [
                new PlacedTrackObject("g_late", TrackObjectType.RaceGate, new Vector3(30f, 3f, 0f), 0f, 0f, GateOrder: 20),
                new PlacedTrackObject("prop", TrackObjectType.TireBarrier, new Vector3(5f, 0.5f, 5f), 0f, 0f),
                new PlacedTrackObject("g_mid", TrackObjectType.NeonRing, new Vector3(20f, 4f, -10f), 0f, 0f, GateOrder: 10),
                new PlacedTrackObject("start", TrackObjectType.StartFinishArch, new Vector3(0f, 2.5f, 10f), 0f, 0f),
            ]);

        TrackCourseBuildResult result = track.BuildRaceCourse();

        Assert.True(result.Success);
        Assert.Null(result.ErrorMessage);
        Assert.NotNull(result.Course);
        RaceCourse course = result.Course!;

        Assert.Equal(3, course.Gates.Count);
        Assert.True(course.Gates[0].IsStartFinish);
        Assert.Equal(new Vector3(0f, 2.5f, 10f), course.Gates[0].Center);
        Assert.Equal(new Vector3(20f, 4f, -10f), course.Gates[1].Center);
        Assert.Equal(new Vector3(30f, 3f, 0f), course.Gates[2].Center);
        Assert.False(course.Gates[1].IsStartFinish);
        Assert.False(course.Gates[2].IsStartFinish);
    }

    [Fact]
    public void BuildRaceCourse_WithoutStartFinishArch_PromotesFirstPlacedGateToGate0()
    {
        var track = new CustomTrackDefinition(
            "no_arch",
            "No Arch Track",
            GroundTextureId.DirtTrack,
            [
                new PlacedTrackObject("first", TrackObjectType.RaceGate, new Vector3(0f, 3.0f, 0f), 90f, 0f),
                new PlacedTrackObject("second", TrackObjectType.NeonRing, new Vector3(-20f, 4.0f, 0f), 90f, 0f),
            ]);

        TrackCourseBuildResult result = track.BuildRaceCourse();
        Assert.True(result.Success);
        Assert.NotNull(result.Course);

        RaceCourse course = result.Course!;
        Assert.Equal(2, course.Gates.Count);
        Assert.True(course.Gates[0].IsStartFinish);
        Assert.Equal(new Vector3(0f, 3.0f, 0f), course.Gates[0].Center);
        Assert.Equal(new Vector3(-20f, 4.0f, 0f), course.Gates[1].Center);
    }

    [Fact]
    public void BuildRaceCourse_ComputesHalfExtentsDiveGateOrientationAndSpawn8mBehindGate0()
    {
        var track = new CustomTrackDefinition(
            "geometry_check",
            "Geometry Check",
            GroundTextureId.StadiumTurf,
            [
                new PlacedTrackObject("start", TrackObjectType.StartFinishArch, new Vector3(10f, 5.0f, 20f), YawDeg: -90f, PitchDeg: 0f),
                new PlacedTrackObject("race", TrackObjectType.RaceGate, new Vector3(30f, 3.0f, 20f), YawDeg: -90f, PitchDeg: 0f, GateOrder: 1),
                new PlacedTrackObject("dive", TrackObjectType.DiveGate, new Vector3(50f, 12.0f, 20f), YawDeg: 0f, PitchDeg: 0f, GateOrder: 2),
                new PlacedTrackObject("ring", TrackObjectType.NeonRing, new Vector3(50f, 4.0f, 0f), YawDeg: 0f, PitchDeg: 0f, GateOrder: 3),
            ]);

        TrackCourseBuildResult result = track.BuildRaceCourse();
        Assert.True(result.Success);
        RaceCourse course = result.Course!;

        // Half extents per type.
        Assert.Equal(3.0f, course.Gates[0].HalfWidth, precision: 4);
        Assert.Equal(2.25f, course.Gates[0].HalfHeight, precision: 4);

        Assert.Equal(2.25f, course.Gates[1].HalfWidth, precision: 4);
        Assert.Equal(1.75f, course.Gates[1].HalfHeight, precision: 4);

        Assert.Equal(2.5f, course.Gates[2].HalfWidth, precision: 4);
        Assert.Equal(2.5f, course.Gates[2].HalfHeight, precision: 4);
        // DiveGate pitched -90 deg faces straight down (-Y).
        Assert.Equal(0f, course.Gates[2].Forward.X, precision: 4);
        Assert.Equal(-1f, course.Gates[2].Forward.Y, precision: 4);
        Assert.Equal(0f, course.Gates[2].Forward.Z, precision: 4);

        Assert.Equal(2.2f, course.Gates[3].HalfWidth, precision: 4);
        Assert.Equal(2.2f, course.Gates[3].HalfHeight, precision: 4);

        // Gate 0 yaw=-90 deg faces +X, so 8m behind is X = 10 - 8 = 2, Z = 20, Y = max(0.35, 5.0 - 2.15) = 2.85.
        Assert.Equal(2.0f, course.SpawnPosition.X, precision: 3);
        Assert.Equal(2.85f, course.SpawnPosition.Y, precision: 3);
        Assert.Equal(20.0f, course.SpawnPosition.Z, precision: 3);

        // Spawn orientation faces Gate 0's forward (+X).
        Vector3 spawnForward = Vector3.Transform(-Vector3.UnitZ, course.SpawnOrientation);
        Assert.Equal(1.0f, spawnForward.X, precision: 3);
        Assert.Equal(0.0f, spawnForward.Y, precision: 3);
        Assert.Equal(0.0f, spawnForward.Z, precision: 3);

        // Verify low Gate 0 clamps SpawnPosition.Y to >= 0.35f.
        var lowTrack = new CustomTrackDefinition(
            "low_gate",
            "Low Gate",
            GroundTextureId.StadiumTurf,
            [
                new PlacedTrackObject("s", TrackObjectType.StartFinishArch, new Vector3(0f, 1.5f, 0f), 0f, 0f),
                new PlacedTrackObject("g", TrackObjectType.RaceGate, new Vector3(0f, 1.5f, -20f), 0f, 0f),
            ]);
        RaceCourse lowCourse = lowTrack.BuildRaceCourse().Course!;
        Assert.Equal(0.35f, lowCourse.SpawnPosition.Y, precision: 4);
        Assert.Equal(8.0f, lowCourse.SpawnPosition.Z, precision: 3);

        // Verify DiveGate accepts downward dive crossing.
        bool crossed = course.TryDetectCrossing(
            course.Gates[2],
            new Vector3(50f, 14f, 20f),
            new Vector3(50f, 10f, 20f),
            out float frac);
        Assert.True(crossed);
        Assert.Equal(0.5f, frac, precision: 3);
    }

    [Fact]
    public void TrackUndoStack_DeepClonesSupportsUndoRedoClearsRedoOnPushAndCapsAt50()
    {
        var stack = new TrackUndoStack();
        Assert.False(stack.CanUndo);
        Assert.False(stack.CanRedo);

        var current = new CustomTrackDefinition("undo_test", "Undo Test");
        Assert.Null(stack.Undo(current));
        Assert.Null(stack.Redo(current));

        // Push snapshot then mutate list on original to prove deep clone isolation.
        stack.PushSnapshot(current);
        current.Objects.Add(new PlacedTrackObject("obj1", TrackObjectType.RaceGate, new Vector3(1f, 2f, 3f), 0f, 0f));

        Assert.True(stack.CanUndo);
        Assert.False(stack.CanRedo);

        CustomTrackDefinition? undone = stack.Undo(current);
        Assert.NotNull(undone);
        Assert.Empty(undone!.Objects);
        Assert.True(stack.CanRedo);
        Assert.False(stack.CanUndo);

        CustomTrackDefinition? redone = stack.Redo(undone);
        Assert.NotNull(redone);
        Assert.Single(redone!.Objects);
        Assert.Equal("obj1", redone.Objects[0].InstanceId);

        // Undo again, then push a new action: redo branch must clear.
        CustomTrackDefinition? undoneAgain = stack.Undo(redone);
        Assert.True(stack.CanRedo);
        stack.PushSnapshot(undoneAgain!);
        Assert.False(stack.CanRedo);

        // Push 65 snapshots -> undo stack must cap at max depth 50.
        stack.Clear();
        Assert.False(stack.CanUndo);
        Assert.False(stack.CanRedo);

        for (int i = 0; i < 65; i++)
        {
            var snap = new CustomTrackDefinition("cap", $"Step {i}");
            stack.PushSnapshot(snap);
        }

        int undoSteps = 0;
        var state = new CustomTrackDefinition("cap", "Final");
        while (stack.CanUndo)
        {
            state = stack.Undo(state)!;
            undoSteps++;
        }

        Assert.Equal(50, undoSteps);
        Assert.Equal("Step 15", state.Name);
    }

    [Fact]
    public void CustomTrackStore_SaveLoadListDelete_RoundTripsAllFields()
    {
        var store = new CustomTrackStore(_tempDir);
        Assert.Empty(store.ListAll());
        Assert.Null(store.Load("nonexistent"));
        Assert.False(store.Delete("nonexistent"));

        var utc = new DateTime(2026, 4, 15, 12, 30, 0, DateTimeKind.Utc);
        var track = new CustomTrackDefinition(
            TrackId: "stadium_night_01",
            Name: "Stadium Night GP",
            GroundTexture: GroundTextureId.DarkNeonGrid,
            Objects:
            [
                new PlacedTrackObject(
                    "sf_0",
                    TrackObjectType.StartFinishArch,
                    new Vector3(1.5f, 2.5f, 12.25f),
                    YawDeg: 45f,
                    PitchDeg: 0f,
                    Scale: 1.1f,
                    Material: TrackMaterialId.NeonCyan,
                    GateOrder: 0),
                new PlacedTrackObject(
                    "dive_1",
                    TrackObjectType.DiveGate,
                    new Vector3(-14.0f, 11.5f, -22.75f),
                    YawDeg: 180f,
                    PitchDeg: 5f,
                    Scale: 1.0f,
                    Material: TrackMaterialId.NeonOrange,
                    GateOrder: 1),
            ],
            UpdatedUtc: utc);

        CustomTrackDefinition saved = store.Save(track);
        Assert.Equal("stadium_night_01", saved.TrackId);

        CustomTrackDefinition? loaded = store.Load("stadium_night_01");
        Assert.NotNull(loaded);
        Assert.Equal(track.TrackId, loaded!.TrackId);
        Assert.Equal(track.Name, loaded.Name);
        Assert.Equal(track.GroundTexture, loaded.GroundTexture);
        Assert.Equal(2, loaded.Objects.Count);
        Assert.Equal(track.Objects[0], loaded.Objects[0]);
        Assert.Equal(track.Objects[1], loaded.Objects[1]);

        IReadOnlyList<CustomTrackDefinition> all = store.ListAll();
        Assert.Single(all);
        Assert.Equal("stadium_night_01", all[0].TrackId);

        Assert.True(store.Delete("stadium_night_01"));
        Assert.Null(store.Load("stadium_night_01"));
        Assert.Empty(store.ListAll());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("../escape")]
    [InlineData("..\\escape")]
    [InlineData("sub/track")]
    [InlineData("sub\\track")]
    public void CustomTrackStore_BlocksPathTraversalAndInvalidIds(string badId)
    {
        var store = new CustomTrackStore(_tempDir);
        Assert.Throws<ArgumentException>(() => store.Load(badId));
        Assert.Throws<ArgumentException>(() => store.Delete(badId));
        Assert.Throws<ArgumentException>(() => store.Save(new CustomTrackDefinition(badId, "Bad")));
    }

    [Fact]
    public void CustomTrackStore_CorruptAndTypeCorruptedJson_ReturnsNullAndListAllSkipsCleanly()
    {
        var store = new CustomTrackStore(_tempDir);
        store.Save(new CustomTrackDefinition("valid_track", "Valid Track"));

        string[] malformedPayloads =
        [
            "{not valid json",
            """{"TrackId":"bad_str","Name":"Bad","Objects":[{"InstanceId":"1","Type":"RaceGate","Position":{"x":"oops","y":2,"z":3},"YawDeg":0,"PitchDeg":0,"Scale":1}]}""",
            """{"TrackId":"bad_null","Name":"Bad","Objects":[{"InstanceId":"1","Type":"RaceGate","Position":{"x":0,"y":null,"z":3},"YawDeg":0,"PitchDeg":0,"Scale":1}]}""",
            """{"TrackId":"bad_inf","Name":"Bad","Objects":[{"InstanceId":"1","Type":"RaceGate","Position":{"x":0,"y":2,"z":1e39},"YawDeg":0,"PitchDeg":0,"Scale":1}]}""",
            """{"TrackId":"bad_scale","Name":"Bad","Objects":[{"InstanceId":"1","Type":"RaceGate","Position":{"x":0,"y":2,"z":3},"YawDeg":0,"PitchDeg":0,"Scale":1e39}]}""",
        ];

        for (int i = 0; i < malformedPayloads.Length; i++)
        {
            string badId = $"corrupt_{i}";
            File.WriteAllText(Path.Combine(_tempDir, $"{badId}.json"), malformedPayloads[i]);
            Assert.Null(store.Load(badId));
        }

        // ListAll skips every corrupt file without throwing and still returns the valid track.
        IReadOnlyList<CustomTrackDefinition> listed = store.ListAll();
        Assert.Single(listed);
        Assert.Equal("valid_track", listed[0].TrackId);
    }

    [Fact]
    public void CustomTrackStore_DefaultStarterAndSampleCourse_AreValid()
    {
        CustomTrackDefinition starter = CustomTrackStore.CreateDefaultStadiumStarterTrack();
        Assert.Equal(GroundTextureId.StadiumTurf, starter.GroundTexture);
        Assert.Empty(starter.Objects);
        Assert.False(starter.BuildRaceCourse().Success);

        CustomTrackDefinition sample = CustomTrackStore.CreateSampleStadiumCourse();
        Assert.Equal(GroundTextureId.StadiumTurf, sample.GroundTexture);
        TrackCourseBuildResult result = sample.BuildRaceCourse();
        Assert.True(result.Success);
        Assert.NotNull(result.Course);
        Assert.Equal(8, result.Course!.Gates.Count);
        Assert.True(result.Course.Gates[0].IsStartFinish);
    }
}
