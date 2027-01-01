using System.Numerics;
using HolyFpv.Core.Platform;
using HolyFpv.Core.Race;
using Xunit;

namespace HolyFpv.Core.Tests.Race;

public sealed class RaceSessionTests : IDisposable
{
    private readonly string _tempDir;

    public RaceSessionTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "holy-fpv-race-tests-" + Guid.NewGuid().ToString("N"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private static RaceCourse CreateMiniLoopCourse()
    {
        // 3-gate triangular loop facing -Z at Gate 0, +X at Gate 1, +Z/+X back to Gate 2 -> Gate 0
        var gates = new List<GateDefinition>
        {
            GateDefinition.FromYawPitch(0, new Vector3(0f, 3f, 0f), yawDeg: 0f, pitchDeg: 0f, halfWidth: 3.0f, halfHeight: 2.25f, isStartFinish: true),
            GateDefinition.FromYawPitch(1, new Vector3(0f, 3f, -20f), yawDeg: -90f, pitchDeg: 0f, halfWidth: 2.25f, halfHeight: 1.75f),
            GateDefinition.FromYawPitch(2, new Vector3(20f, 3f, 0f), yawDeg: 90f, pitchDeg: 0f, halfWidth: 2.25f, halfHeight: 1.75f),
        };

        return new RaceCourse(
            CourseId: "mini_test_loop",
            DisplayName: "Mini Test Loop",
            SpawnPosition: new Vector3(0f, 0.25f, 8f),
            SpawnOrientation: Quaternion.Identity,
            Gates: gates);
    }

    private static RaceUpdateResult FlyThroughGate(RaceSession session, GateDefinition gate, float dt = 0.25f)
    {
        Vector3 prevPos = gate.Center - gate.Forward * 3f;
        Vector3 currPos = gate.Center + gate.Forward * 3f;
        return session.Update(prevPos, currPos, Quaternion.Identity, dt);
    }

    private static void FinishCountdown(RaceSession session, float countdownSec = 3f)
    {
        const float dt = 0.5f;
        int steps = (int)MathF.Ceiling(countdownSec / dt);
        var pos = new Vector3(0f, 0.25f, 8f);
        for (int i = 0; i < steps; i++)
        {
            session.Update(pos, pos, Quaternion.Identity, dt);
        }
    }

    [Fact]
    public void HighSpeedTunnelingCrossing_180KmhSingleFrame_DetectsGatePass()
    {
        var course = BandoCourseData.CreateDefaultCourse();
        var gate0 = course.Gates[0];

        // 180 km/h = 50 m/s. Even across a coarse 0.1s frame (5.0m displacement) or 1/60s (0.833m),
        // the drone tunnels completely through the gate plane in a single step.
        float speedMs = 50f;
        float coarseDt = 0.1f;
        float halfStep = speedMs * coarseDt * 0.5f;

        Vector3 prevPos = gate0.Center - gate0.Forward * halfStep + gate0.Right * 1.2f + gate0.Up * 0.5f;
        Vector3 currPos = gate0.Center + gate0.Forward * halfStep + gate0.Right * 1.2f + gate0.Up * 0.5f;

        bool crossed = course.TryDetectCrossing(gate0, prevPos, currPos, out float fraction);

        Assert.True(crossed);
        Assert.Equal(0.5f, fraction, precision: 4);

        // Passing outside the gate rectangle (width/height) at 180 km/h must NOT register.
        Vector3 outsidePrev = gate0.Center - gate0.Forward * halfStep + gate0.Right * (gate0.HalfWidth + 0.25f);
        Vector3 outsideCurr = gate0.Center + gate0.Forward * halfStep + gate0.Right * (gate0.HalfWidth + 0.25f);
        Assert.False(course.TryDetectCrossing(gate0, outsidePrev, outsideCurr, out _));

        // Also verify RaceSession accepts the 180 km/h single-frame crossing.
        var session = new RaceSession();
        session.Start(course, RaceFormat.ThreeLapRace, "race_5in_6s", isStockRanked: true, countdownSec: 0f);
        RaceUpdateResult result = session.Update(prevPos, currPos, Quaternion.Identity, coarseDt);

        Assert.True(result.GatePassed);
        Assert.Equal(0, result.PassedGateIndex);
        Assert.Equal(1, session.NextGateIndex);
    }

    [Fact]
    public void BackwardsCrossing_AndOutOfOrderGate_AreRejected()
    {
        var course = CreateMiniLoopCourse();
        var gate0 = course.Gates[0];
        var gate1 = course.Gates[1];
        var gate2 = course.Gates[2];

        // Direct geometry check: crossing Gate 0 backwards must be rejected.
        Vector3 backPrev = gate0.Center + gate0.Forward * 2f;
        Vector3 backCurr = gate0.Center - gate0.Forward * 2f;
        Assert.False(course.TryDetectCrossing(gate0, backPrev, backCurr, out _));

        var session = new RaceSession();
        session.Start(course, RaceFormat.ThreeLapRace, "freestyle_5in_6s", isStockRanked: true, countdownSec: 0f);

        // Backwards through Gate 0 in session -> rejected.
        var backResult = session.Update(backPrev, backCurr, Quaternion.Identity, 0.1f);
        Assert.False(backResult.GatePassed);
        Assert.Equal(0, session.NextGateIndex);

        // Out-of-order through Gate 1 before Gate 0 -> rejected.
        var outOfOrderBeforeStart = FlyThroughGate(session, gate1, 0.1f);
        Assert.False(outOfOrderBeforeStart.GatePassed);
        Assert.Equal(0, session.NextGateIndex);

        // Valid Gate 0 crossing -> advances to Gate 1.
        var validStart = FlyThroughGate(session, gate0, 0.1f);
        Assert.True(validStart.GatePassed);
        Assert.Equal(0, validStart.PassedGateIndex);
        Assert.Equal(1, session.NextGateIndex);

        // Out-of-order through Gate 2 while expecting Gate 1 -> rejected.
        var skippedGate1 = FlyThroughGate(session, gate2, 0.1f);
        Assert.False(skippedGate1.GatePassed);
        Assert.Equal(1, session.NextGateIndex);

        // Backwards through Gate 1 -> rejected.
        var backGate1 = session.Update(
            gate1.Center + gate1.Forward * 2f,
            gate1.Center - gate1.Forward * 2f,
            Quaternion.Identity,
            0.1f);
        Assert.False(backGate1.GatePassed);
        Assert.Equal(1, session.NextGateIndex);
    }

    [Fact]
    public void ThreeLapRace_CompletesAfterThirdLap_AndRecordsStockPersonalBest()
    {
        var course = CreateMiniLoopCourse();
        var store = new RaceRecordStore(_tempDir);
        var session = new RaceSession();

        session.Start(
            course,
            RaceFormat.ThreeLapRace,
            "race_5in_6s",
            isStockRanked: true,
            existingPbTotalOrLapSec: null,
            referenceSplits: null,
            countdownSec: 3f);

        Assert.Equal(RaceState.Countdown, session.State);
        Assert.Equal(3, session.TotalLaps);
        Assert.True(session.IsRanked);

        FinishCountdown(session, 3f);
        Assert.Equal(RaceState.Running, session.State);
        Assert.Equal(1, session.CurrentLap);
        Assert.Equal(0, session.NextGateIndex);

        // Launch through Gate 0 -> starts Lap 1 (not a completed lap yet).
        var launchResult = FlyThroughGate(session, course.Gates[0], dt: 0.4f);
        Assert.True(launchResult.GatePassed);
        Assert.False(launchResult.LapCompleted);
        Assert.False(launchResult.RaceFinished);
        Assert.Equal(1, session.CurrentLap);
        Assert.Equal(1, session.NextGateIndex);

        // Complete 3 full laps: Gate 1 -> Gate 2 -> Gate 0 (x3)
        RaceUpdateResult finalResult = default;
        for (int lap = 1; lap <= 3; lap++)
        {
            var g1 = FlyThroughGate(session, course.Gates[1], dt: 1.0f);
            Assert.True(g1.GatePassed);
            Assert.Equal(1, g1.PassedGateIndex);
            Assert.False(g1.LapCompleted);

            var g2 = FlyThroughGate(session, course.Gates[2], dt: 1.0f);
            Assert.True(g2.GatePassed);
            Assert.Equal(2, g2.PassedGateIndex);
            Assert.False(g2.LapCompleted);

            var finishGate = FlyThroughGate(session, course.Gates[0], dt: 1.0f);
            Assert.True(finishGate.GatePassed);
            Assert.Equal(0, finishGate.PassedGateIndex);
            Assert.True(finishGate.LapCompleted);
            Assert.NotNull(finishGate.CompletedLapSec);

            if (lap < 3)
            {
                Assert.False(finishGate.RaceFinished);
                Assert.Equal(lap + 1, session.CurrentLap);
                Assert.Equal(RaceState.Running, session.State);
            }
            else
            {
                finalResult = finishGate;
            }
        }

        Assert.True(finalResult.RaceFinished);
        Assert.True(finalResult.NewPersonalBest);
        Assert.Equal(RaceState.Finished, session.State);
        Assert.NotNull(session.BestLapSec);
        Assert.NotNull(session.LastLapSec);
        Assert.NotNull(session.ActiveRecording);
        Assert.True(session.ActiveRecording!.Samples.Count > 10);

        // Save PB to store and verify round-trip.
        var pb = new PersonalBestRecord(
            course.CourseId,
            session.DronePresetId,
            RaceFormat.ThreeLapRace,
            session.ElapsedSec,
            session.BestGateSplits.ToArray(),
            DateTime.UtcNow);

        Assert.True(store.TrySavePersonalBest(pb, isRanked: session.IsRanked));
        var loaded = store.GetPersonalBest(course.CourseId, session.DronePresetId, RaceFormat.ThreeLapRace);
        Assert.NotNull(loaded);
        Assert.Equal(session.ElapsedSec, loaded!.BestTimeSec, precision: 3);
    }

    [Fact]
    public void RollingHotlap_RollsOverContinuously_AndSavesBestSingleLap()
    {
        var course = CreateMiniLoopCourse();
        var session = new RaceSession();

        session.Start(
            course,
            RaceFormat.RollingHotlap,
            "freestyle_5in_6s",
            isStockRanked: true,
            existingPbTotalOrLapSec: null,
            referenceSplits: null,
            countdownSec: 0f);

        Assert.Equal(RaceState.Running, session.State);
        Assert.Equal(0, session.TotalLaps); // unlimited

        // Pass Gate 0 to begin Lap 1
        var startPass = FlyThroughGate(session, course.Gates[0], dt: 0.5f);
        Assert.True(startPass.GatePassed);
        Assert.False(startPass.LapCompleted);

        // Lap 1: slower (~6.0s)
        FlyThroughGate(session, course.Gates[1], dt: 2.0f);
        FlyThroughGate(session, course.Gates[2], dt: 2.0f);
        var lap1Done = FlyThroughGate(session, course.Gates[0], dt: 2.0f);

        Assert.True(lap1Done.LapCompleted);
        Assert.False(lap1Done.RaceFinished);
        Assert.True(lap1Done.NewPersonalBest);
        Assert.Equal(RaceState.Running, session.State);
        Assert.Equal(2, session.CurrentLap);
        float lap1Time = lap1Done.CompletedLapSec!.Value;
        Assert.Equal(lap1Time, session.BestLapSec!.Value, precision: 3);
        var lap1BestGhost = session.BestLapGhost;
        Assert.NotNull(lap1BestGhost);

        // Lap 2: faster (~3.0s) -> beats Lap 1, sets negative split delta & updates BestLapGhost!
        FlyThroughGate(session, course.Gates[1], dt: 1.0f);
        FlyThroughGate(session, course.Gates[2], dt: 1.0f);
        var lap2Done = FlyThroughGate(session, course.Gates[0], dt: 1.0f);

        Assert.True(lap2Done.LapCompleted);
        Assert.False(lap2Done.RaceFinished);
        Assert.True(lap2Done.NewPersonalBest);
        Assert.Equal(3, session.CurrentLap);
        float lap2Time = lap2Done.CompletedLapSec!.Value;
        Assert.True(lap2Time < lap1Time);
        Assert.Equal(lap2Time, session.BestLapSec!.Value, precision: 3);
        Assert.NotNull(session.BestLapGhost);
        Assert.Equal(lap2Time, session.BestLapGhost!.TotalTimeSec, precision: 3);
        Assert.NotNull(lap2Done.SplitDeltaSec);
        Assert.True(lap2Done.SplitDeltaSec!.Value < 0f);

        // Lap 3: slower (~4.5s) -> still rolls over continuously without overwriting BestLapSec
        FlyThroughGate(session, course.Gates[1], dt: 1.5f);
        FlyThroughGate(session, course.Gates[2], dt: 1.5f);
        var lap3Done = FlyThroughGate(session, course.Gates[0], dt: 1.5f);

        Assert.True(lap3Done.LapCompleted);
        Assert.False(lap3Done.RaceFinished);
        Assert.False(lap3Done.NewPersonalBest);
        Assert.Equal(RaceState.Running, session.State);
        Assert.Equal(4, session.CurrentLap);
        Assert.Equal(lap2Time, session.BestLapSec!.Value, precision: 3);
    }

    [Fact]
    public void CustomPhysicsPreset_MarksRunUnranked_AndDoesNotOverwriteStockPb()
    {
        var course = CreateMiniLoopCourse();
        var store = new RaceRecordStore(_tempDir);

        // Existing stock PB = 20.0s
        var stockPb = new PersonalBestRecord(
            course.CourseId,
            "freestyle_5in_6s",
            RaceFormat.ThreeLapRace,
            20.0f,
            [6.5f, 13.0f, 20.0f],
            DateTime.UtcNow);
        Assert.True(store.TrySavePersonalBest(stockPb, isRanked: true));

        // Run a much faster custom-physics unranked race (~9.5s)
        var session = new RaceSession();
        session.Start(
            course,
            RaceFormat.ThreeLapRace,
            "freestyle_5in_6s",
            isStockRanked: false,
            existingPbTotalOrLapSec: stockPb.BestTimeSec,
            referenceSplits: null,
            countdownSec: 0f);

        Assert.False(session.IsRanked);

        FlyThroughGate(session, course.Gates[0], dt: 0.2f);
        RaceUpdateResult finish = default;
        for (int lap = 1; lap <= 3; lap++)
        {
            FlyThroughGate(session, course.Gates[1], dt: 1.0f);
            FlyThroughGate(session, course.Gates[2], dt: 1.0f);
            finish = FlyThroughGate(session, course.Gates[0], dt: 1.0f);
        }

        Assert.True(finish.RaceFinished);
        Assert.True(session.ElapsedSec < stockPb.BestTimeSec);
        Assert.False(finish.NewPersonalBest);

        // RaceRecordStore must refuse to overwrite stock PB when isRanked is false
        var unrankedRecord = new PersonalBestRecord(
            course.CourseId,
            "freestyle_5in_6s",
            RaceFormat.ThreeLapRace,
            session.ElapsedSec,
            [],
            DateTime.UtcNow);

        Assert.False(store.TrySavePersonalBest(unrankedRecord, isRanked: false));

        var stored = store.GetPersonalBest(course.CourseId, "freestyle_5in_6s", RaceFormat.ThreeLapRace);
        Assert.NotNull(stored);
        Assert.Equal(20.0f, stored!.BestTimeSec, precision: 3);

        // Platform service must also ignore unranked leaderboard submissions
        var platform = new LocalPlatformServices(_tempDir, "TestPilot");
        platform.SubmitLeaderboardTime("bando_3lap_freestyle", 9.5, isRanked: false);
        Assert.Empty(platform.BestLeaderboardTimes);

        platform.SubmitLeaderboardTime("bando_3lap_freestyle", 20.0, isRanked: true);
        Assert.Equal(20.0, platform.BestLeaderboardTimes["bando_3lap_freestyle"], precision: 3);
        platform.UnlockAchievement("first_bando_finish");
        Assert.Contains("first_bando_finish", platform.UnlockedAchievements);
    }

    [Fact]
    public void Restart_AbortsInProgressRun_AndReturnsToCountdown()
    {
        var course = CreateMiniLoopCourse();
        var session = new RaceSession();

        session.Start(course, RaceFormat.ThreeLapRace, "race_5in_6s", isStockRanked: true, countdownSec: 3f);
        FinishCountdown(session, 3f);

        // Fly partway through Lap 1
        FlyThroughGate(session, course.Gates[0], dt: 0.4f);
        FlyThroughGate(session, course.Gates[1], dt: 1.2f);
        Assert.Equal(RaceState.Running, session.State);
        Assert.Equal(2, session.NextGateIndex);
        Assert.True(session.ElapsedSec > 1.0f);
        Assert.NotNull(session.ActiveRecording);
        Assert.True(session.ActiveRecording!.Samples.Count > 0);

        // Restart mid-run
        session.Restart();

        Assert.Equal(RaceState.Countdown, session.State);
        Assert.Equal(3f, session.CountdownRemainingSec, precision: 4);
        Assert.Equal(1, session.CurrentLap);
        Assert.Equal(0, session.NextGateIndex);
        Assert.Equal(0f, session.ElapsedSec, precision: 5);
        Assert.Equal(0f, session.CurrentLapElapsedSec, precision: 5);
        Assert.Null(session.LastLapSec);
        Assert.Null(session.BestLapSec);
        Assert.Null(session.SplitDeltaSec);
        Assert.Null(session.BestLapGhost);
        Assert.True(session.ActiveRecording is null || session.ActiveRecording.Samples.Count == 0);
    }

    [Fact]
    public void RaceRecordStore_CorruptJson_ReturnsNullWithoutThrowing()
    {
        Directory.CreateDirectory(_tempDir);
        var store = new RaceRecordStore(_tempDir);

        // Save valid PB and ghost first to discover/create files, then corrupt them on disk.
        var validPb = new PersonalBestRecord(
            BandoCourseData.CourseId,
            "freestyle_5in_6s",
            RaceFormat.ThreeLapRace,
            42.5f,
            [14.0f, 28.2f, 42.5f],
            DateTime.UtcNow);
        Assert.True(store.TrySavePersonalBest(validPb, isRanked: true));

        var validGhost = new GhostTrack
        {
            CourseId = BandoCourseData.CourseId,
            DronePresetId = "freestyle_5in_6s",
            Format = RaceFormat.ThreeLapRace,
            TotalTimeSec = 42.5f,
            SampleIntervalSec = 1f / 30f,
            Samples =
            [
                new GhostSample(0f, Vector3.Zero, Quaternion.Identity),
                new GhostSample(1f, new Vector3(0f, 3f, -10f), Quaternion.Identity),
            ],
        };
        store.SaveGhost(validGhost);

        foreach (string jsonFile in Directory.EnumerateFiles(_tempDir, "*.json"))
        {
            File.WriteAllText(jsonFile, "{ \"corrupt\": [ not valid json ");
        }

        Assert.Null(store.GetPersonalBest(BandoCourseData.CourseId, "freestyle_5in_6s", RaceFormat.ThreeLapRace));
        Assert.Null(store.LoadGhost(BandoCourseData.CourseId, "freestyle_5in_6s", RaceFormat.ThreeLapRace));

        // Missing entries also return null cleanly.
        Assert.Null(store.GetPersonalBest("nonexistent_course", "race_5in_6s", RaceFormat.RollingHotlap));
        Assert.Null(store.LoadGhost("nonexistent_course", "race_5in_6s", RaceFormat.RollingHotlap));

        // Slower ranked time must never overwrite an existing faster PB.
        Assert.True(store.TrySavePersonalBest(validPb, isRanked: true));
        var slowerPb = validPb with { BestTimeSec = 50.0f };
        Assert.False(store.TrySavePersonalBest(slowerPb, isRanked: true));
        Assert.Equal(42.5f, store.GetPersonalBest(BandoCourseData.CourseId, "freestyle_5in_6s", RaceFormat.ThreeLapRace)!.BestTimeSec, precision: 3);
    }

    [Fact]
    public void RollingHotlap_WithExistingFasterPbSplits_PreservesReferenceSplitsOnSlowerLap()
    {
        var course = CreateMiniLoopCourse();
        var session = new RaceSession();

        // Existing faster PB = 3.0s with splits [1.0s, 2.0s, 3.0s]
        session.Start(
            course,
            RaceFormat.RollingHotlap,
            "race_5in_6s",
            isStockRanked: true,
            existingPbTotalOrLapSec: 3.0f,
            referenceSplits: [1.0f, 2.0f, 3.0f],
            countdownSec: 0f);

        FlyThroughGate(session, course.Gates[0], dt: 0.4f);

        // Lap 1: slower (~6.0s) -> positive split delta against 3.0s PB, must NOT overwrite PB splits
        FlyThroughGate(session, course.Gates[1], dt: 2.0f);
        FlyThroughGate(session, course.Gates[2], dt: 2.0f);
        var lap1 = FlyThroughGate(session, course.Gates[0], dt: 2.0f);
        Assert.False(lap1.NewPersonalBest);
        Assert.NotNull(lap1.SplitDeltaSec);
        Assert.True(lap1.SplitDeltaSec!.Value > 2.0f);

        // Lap 2: faster than Lap 1 (~4.5s) but still slower than 3.0s PB -> split delta must STILL be positive!
        FlyThroughGate(session, course.Gates[1], dt: 1.5f);
        FlyThroughGate(session, course.Gates[2], dt: 1.5f);
        var lap2 = FlyThroughGate(session, course.Gates[0], dt: 1.5f);
        Assert.False(lap2.NewPersonalBest);
        Assert.NotNull(lap2.SplitDeltaSec);
        Assert.True(lap2.SplitDeltaSec!.Value > 0.5f);
    }

    [Fact]
    public void CountdownExpiresMidFrame_GhostSampleZeroUsesInterpolatedStepStartPos()
    {
        var course = CreateMiniLoopCourse();
        var session = new RaceSession();
        session.Start(course, RaceFormat.ThreeLapRace, "freestyle_5in_6s", isStockRanked: true, countdownSec: 0.05f);

        // Single step of 0.10s crosses countdown expiration halfway (startFrac = 0.5, overflowDt = 0.05s).
        var prevPos = new Vector3(0f, 3f, 20f);
        var currPos = new Vector3(0f, 3f, 10f);
        Vector3 expectedStepStartPos = Vector3.Lerp(prevPos, currPos, 0.5f); // (0, 3, 15)

        session.Update(prevPos, currPos, Quaternion.Identity, dt: 0.10f);

        Assert.Equal(RaceState.Running, session.State);
        Assert.NotNull(session.ActiveRecording);
        Assert.True(session.ActiveRecording!.Samples.Count >= 2);

        // Sample 0 at t=0 must be at the interpolated countdown-end position (0, 3, 15), NOT currPos (0, 3, 10).
        GhostSample sample0 = session.ActiveRecording.Samples[0];
        Assert.Equal(0f, sample0.TimeSec, precision: 5);
        Assert.Equal(expectedStepStartPos.X, sample0.Position.X, precision: 4);
        Assert.Equal(expectedStepStartPos.Y, sample0.Position.Y, precision: 4);
        Assert.Equal(expectedStepStartPos.Z, sample0.Position.Z, precision: 4);

        // Next sample must advance monotonically forward (toward currPos.Z = 10), never jump backwards.
        GhostSample sample1 = session.ActiveRecording.Samples[1];
        Assert.True(sample1.Position.Z < sample0.Position.Z);
    }
}
