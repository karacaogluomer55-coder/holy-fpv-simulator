using System.Numerics;

namespace HolyFpv.Core.Race;

public enum RaceFormat
{
    ThreeLapRace,
    RollingHotlap,
}

public enum RaceState
{
    Idle,
    Countdown,
    Running,
    Finished,
}

public readonly record struct RaceUpdateResult(
    bool GatePassed,
    int? PassedGateIndex,
    bool LapCompleted,
    float? CompletedLapSec,
    bool RaceFinished,
    bool NewPersonalBest,
    float? SplitDeltaSec);

/// <summary>
/// Manages countdown, strict sequential gate validation, 3-Lap vs Rolling Hotlap timing,
/// ranked/unranked personal-best rules, split deltas, and 30 Hz ghost recording.
/// </summary>
public sealed class RaceSession
{
    public const int DefaultThreeLapCount = 3;
    public const float GhostSampleIntervalSec = GhostTrack.DefaultSampleIntervalSec;

    private RaceCourse? _course;
    private float _initialCountdownSec = 3f;
    private float? _initialExistingPbSec;
    private float? _activePbThresholdSec;
    private float[]? _initialReferenceSplits;
    private float[]? _activeReferenceSplits;

    private bool _hasCrossedStart;
    private float[] _currentLapSplits = [];
    private readonly List<float> _raceSplits = [];
    private float[] _bestGateSplits = [];

    private GhostTrack? _currentLapRecording;
    private float _activeGhostAccumulator;
    private float _lapGhostAccumulator;

    public RaceState State { get; private set; } = RaceState.Idle;

    public RaceFormat Format { get; private set; } = RaceFormat.ThreeLapRace;

    public int TotalLaps { get; private set; }

    public int CurrentLap { get; private set; }

    public int NextGateIndex { get; private set; }

    public float CountdownRemainingSec { get; private set; }

    public float ElapsedSec { get; private set; }

    public float CurrentLapElapsedSec { get; private set; }

    public float? LastLapSec { get; private set; }

    public float? BestLapSec { get; private set; }

    public float? SplitDeltaSec { get; private set; }

    public bool IsRanked { get; private set; }

    public string DronePresetId { get; private set; } = string.Empty;

    public GhostTrack? ActiveRecording { get; private set; }

    public GhostTrack? BestLapGhost { get; private set; }

    public RaceCourse? Course => _course;

    public IReadOnlyList<float> BestGateSplits => _bestGateSplits;

    public void Start(
        RaceCourse course,
        RaceFormat format,
        string dronePresetId,
        bool isStockRanked,
        float? existingPbTotalOrLapSec = null,
        IReadOnlyList<float>? referenceSplits = null,
        float countdownSec = 3f)
    {
        ArgumentNullException.ThrowIfNull(course);
        if (string.IsNullOrWhiteSpace(dronePresetId))
        {
            throw new ArgumentException("Drone preset ID must be non-empty.", nameof(dronePresetId));
        }

        if (!float.IsFinite(countdownSec) || countdownSec < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(countdownSec), "Countdown duration must be non-negative and finite.");
        }

        _course = course;
        Format = format;
        DronePresetId = dronePresetId;
        IsRanked = isStockRanked;
        TotalLaps = format == RaceFormat.ThreeLapRace ? DefaultThreeLapCount : 0;

        _initialCountdownSec = countdownSec;
        _initialExistingPbSec = existingPbTotalOrLapSec;
        _initialReferenceSplits = referenceSplits is { Count: > 0 } ? referenceSplits.ToArray() : null;

        ResetRunState();
    }

    public void Restart()
    {
        if (_course is null)
        {
            throw new InvalidOperationException("Cannot restart a RaceSession before Start has been called.");
        }

        ResetRunState();
    }

    public RaceUpdateResult Update(Vector3 prevPos, Vector3 currPos, Quaternion orientation, float dt)
    {
        if (_course is null || !float.IsFinite(dt) || dt <= 0f)
        {
            return default;
        }

        if (State is RaceState.Idle or RaceState.Finished)
        {
            return default;
        }

        Quaternion normalizedOrientation = NormalizeOrIdentity(orientation);
        float activeDt = dt;
        Vector3 stepStartPos = prevPos;

        if (State == RaceState.Countdown)
        {
            CountdownRemainingSec -= dt;
            if (CountdownRemainingSec > 0f)
            {
                return default;
            }

            float overflowDt = -CountdownRemainingSec;
            CountdownRemainingSec = 0f;
            State = RaceState.Running;

            if (overflowDt <= 1e-6f)
            {
                BeginRunningRecordings(currPos, normalizedOrientation);
                return default;
            }

            float startFrac = Math.Clamp((dt - overflowDt) / dt, 0f, 1f);
            stepStartPos = Vector3.Lerp(prevPos, currPos, startFrac);
            BeginRunningRecordings(stepStartPos, normalizedOrientation);
            activeDt = overflowDt;
        }

        float prevElapsed = ElapsedSec;
        float prevLapElapsed = CurrentLapElapsedSec;

        // Detect crossing on the single active sequential gate only.
        GateDefinition expectedGate = _course.Gates[NextGateIndex];
        bool crossed = _course.TryDetectCrossing(expectedGate, stepStartPos, currPos, out float crossingFraction);

        if (!crossed)
        {
            ElapsedSec = prevElapsed + activeDt;
            CurrentLapElapsedSec = prevLapElapsed + activeDt;
            AppendGhostSamples(ActiveRecording, ref _activeGhostAccumulator, prevElapsed, activeDt, stepStartPos, currPos, normalizedOrientation);
            if (_currentLapRecording is not null && !ReferenceEquals(_currentLapRecording, ActiveRecording))
            {
                AppendGhostSamples(_currentLapRecording, ref _lapGhostAccumulator, prevLapElapsed, activeDt, stepStartPos, currPos, normalizedOrientation);
            }

            return default;
        }

        int passedIndex = expectedGate.Index;
        float crossingDt = crossingFraction * activeDt;
        float postCrossingDt = (1f - crossingFraction) * activeDt;
        Vector3 crossingPos = Vector3.Lerp(stepStartPos, currPos, crossingFraction);
        float totalAtCrossing = prevElapsed + crossingDt;
        float lapAtCrossing = prevLapElapsed + crossingDt;

        // First Gate 0 pass after launching from the pad starts Lap 1 rather than completing a lap.
        if (!_hasCrossedStart && passedIndex == 0)
        {
            _hasCrossedStart = true;
            NextGateIndex = _course.Gates.Count > 1 ? 1 : 0;
            ElapsedSec = prevElapsed + activeDt;

            if (Format == RaceFormat.RollingHotlap)
            {
                // Flying start from Gate 0: reset lap timer and lap ghost right at the crossing instant.
                CurrentLapElapsedSec = postCrossingDt;
                StartFreshHotlapRecording(crossingPos, normalizedOrientation);
                if (postCrossingDt > 1e-6f)
                {
                    AppendGhostSamples(ActiveRecording, ref _activeGhostAccumulator, 0f, postCrossingDt, crossingPos, currPos, normalizedOrientation);
                }
            }
            else
            {
                CurrentLapElapsedSec = prevLapElapsed + activeDt;
                AppendGhostSamples(ActiveRecording, ref _activeGhostAccumulator, prevElapsed, activeDt, stepStartPos, currPos, normalizedOrientation);
                if (_currentLapRecording is not null && !ReferenceEquals(_currentLapRecording, ActiveRecording))
                {
                    AppendGhostSamples(_currentLapRecording, ref _lapGhostAccumulator, prevLapElapsed, activeDt, stepStartPos, currPos, normalizedOrientation);
                }
            }

            return new RaceUpdateResult(
                GatePassed: true,
                PassedGateIndex: passedIndex,
                LapCompleted: false,
                CompletedLapSec: null,
                RaceFinished: false,
                NewPersonalBest: false,
                SplitDeltaSec: null);
        }

        // Standard intermediate gate or lap-completing Gate 0 crossing.
        int lapGateOrder = passedIndex == 0 ? _course.Gates.Count - 1 : passedIndex - 1;
        if (lapGateOrder >= 0 && lapGateOrder < _currentLapSplits.Length)
        {
            _currentLapSplits[lapGateOrder] = lapAtCrossing;
        }

        _raceSplits.Add(totalAtCrossing);
        float? splitDelta = ComputeSplitDelta(lapGateOrder, lapAtCrossing, totalAtCrossing);
        SplitDeltaSec = splitDelta;

        bool isLapCompletion = passedIndex == 0;
        if (!isLapCompletion)
        {
            NextGateIndex = (passedIndex + 1) % _course.Gates.Count;
            ElapsedSec = prevElapsed + activeDt;
            CurrentLapElapsedSec = prevLapElapsed + activeDt;

            AppendGhostSamples(ActiveRecording, ref _activeGhostAccumulator, prevElapsed, activeDt, stepStartPos, currPos, normalizedOrientation);
            if (_currentLapRecording is not null && !ReferenceEquals(_currentLapRecording, ActiveRecording))
            {
                AppendGhostSamples(_currentLapRecording, ref _lapGhostAccumulator, prevLapElapsed, activeDt, stepStartPos, currPos, normalizedOrientation);
            }

            return new RaceUpdateResult(
                GatePassed: true,
                PassedGateIndex: passedIndex,
                LapCompleted: false,
                CompletedLapSec: null,
                RaceFinished: false,
                NewPersonalBest: false,
                SplitDeltaSec: splitDelta);
        }

        // Lap completed on Gate 0!
        float completedLapSec = lapAtCrossing;
        LastLapSec = completedLapSec;

        // Finish recording samples up to the exact Gate 0 crossing point.
        if (crossingDt > 1e-6f)
        {
            AppendGhostSamples(ActiveRecording, ref _activeGhostAccumulator, prevElapsed, crossingDt, stepStartPos, crossingPos, normalizedOrientation);
            if (_currentLapRecording is not null && !ReferenceEquals(_currentLapRecording, ActiveRecording))
            {
                AppendGhostSamples(_currentLapRecording, ref _lapGhostAccumulator, prevLapElapsed, crossingDt, stepStartPos, crossingPos, normalizedOrientation);
            }
        }

        FinalizeGhostAt(
            Format == RaceFormat.RollingHotlap ? ActiveRecording : _currentLapRecording,
            completedLapSec,
            crossingPos,
            normalizedOrientation);

        bool beatSessionBestLap = !BestLapSec.HasValue || completedLapSec < BestLapSec.Value;
        if (beatSessionBestLap)
        {
            BestLapSec = completedLapSec;
            BestLapGhost = Format == RaceFormat.RollingHotlap ? ActiveRecording : _currentLapRecording;

            if (Format == RaceFormat.RollingHotlap)
            {
                _bestGateSplits = _currentLapSplits.ToArray();
                if (_activeReferenceSplits is null || !_initialExistingPbSec.HasValue)
                {
                    _activeReferenceSplits = _currentLapSplits.ToArray();
                }
            }
        }

        if (Format == RaceFormat.ThreeLapRace && CurrentLap >= TotalLaps)
        {
            // Race finished on Lap 3!
            ElapsedSec = totalAtCrossing;
            CurrentLapElapsedSec = completedLapSec;
            State = RaceState.Finished;
            FinalizeGhostAt(ActiveRecording, totalAtCrossing, crossingPos, normalizedOrientation);

            bool isNewPb = IsRanked && (!_activePbThresholdSec.HasValue || totalAtCrossing < _activePbThresholdSec.Value);
            if (isNewPb)
            {
                _activePbThresholdSec = totalAtCrossing;
                _bestGateSplits = _raceSplits.ToArray();
            }

            return new RaceUpdateResult(
                GatePassed: true,
                PassedGateIndex: passedIndex,
                LapCompleted: true,
                CompletedLapSec: completedLapSec,
                RaceFinished: true,
                NewPersonalBest: isNewPb,
                SplitDeltaSec: splitDelta);
        }

        // Roll over to next lap (ThreeLapRace lap 1->2 or 2->3, or RollingHotlap continuously).
        bool newHotlapPb = false;
        if (Format == RaceFormat.RollingHotlap)
        {
            newHotlapPb = IsRanked && (!_activePbThresholdSec.HasValue || completedLapSec < _activePbThresholdSec.Value);
            if (newHotlapPb)
            {
                _activePbThresholdSec = completedLapSec;
                _bestGateSplits = _currentLapSplits.ToArray();
                _activeReferenceSplits = _currentLapSplits.ToArray();
            }
        }

        CurrentLap++;
        NextGateIndex = _course.Gates.Count > 1 ? 1 : 0;
        ElapsedSec = prevElapsed + activeDt;
        CurrentLapElapsedSec = postCrossingDt;
        Array.Clear(_currentLapSplits);

        if (Format == RaceFormat.RollingHotlap)
        {
            StartFreshHotlapRecording(crossingPos, normalizedOrientation);
            if (postCrossingDt > 1e-6f)
            {
                AppendGhostSamples(ActiveRecording, ref _activeGhostAccumulator, 0f, postCrossingDt, crossingPos, currPos, normalizedOrientation);
            }
        }
        else
        {
            if (postCrossingDt > 1e-6f)
            {
                AppendGhostSamples(ActiveRecording, ref _activeGhostAccumulator, totalAtCrossing, postCrossingDt, crossingPos, currPos, normalizedOrientation);
            }

            StartFreshLapGhost(crossingPos, normalizedOrientation);
            if (postCrossingDt > 1e-6f)
            {
                AppendGhostSamples(_currentLapRecording, ref _lapGhostAccumulator, 0f, postCrossingDt, crossingPos, currPos, normalizedOrientation);
            }
        }

        return new RaceUpdateResult(
            GatePassed: true,
            PassedGateIndex: passedIndex,
            LapCompleted: true,
            CompletedLapSec: completedLapSec,
            RaceFinished: false,
            NewPersonalBest: newHotlapPb,
            SplitDeltaSec: splitDelta);
    }

    private void ResetRunState()
    {
        CurrentLap = 1;
        NextGateIndex = 0;
        ElapsedSec = 0f;
        CurrentLapElapsedSec = 0f;
        LastLapSec = null;
        BestLapSec = null;
        SplitDeltaSec = null;
        ActiveRecording = null;
        BestLapGhost = null;
        _currentLapRecording = null;
        _hasCrossedStart = false;
        _activeGhostAccumulator = 0f;
        _lapGhostAccumulator = 0f;

        _activePbThresholdSec = _initialExistingPbSec;
        _activeReferenceSplits = _initialReferenceSplits is not null ? _initialReferenceSplits.ToArray() : null;
        _currentLapSplits = _course is not null ? new float[_course.Gates.Count] : [];
        _raceSplits.Clear();
        _bestGateSplits = [];

        if (_initialCountdownSec > 0f)
        {
            CountdownRemainingSec = _initialCountdownSec;
            State = RaceState.Countdown;
        }
        else
        {
            CountdownRemainingSec = 0f;
            State = RaceState.Running;
            if (_course is not null)
            {
                BeginRunningRecordings(_course.SpawnPosition, _course.SpawnOrientation);
            }
        }
    }

    private void BeginRunningRecordings(Vector3 startPos, Quaternion startOrientation)
    {
        if (_course is null)
        {
            return;
        }

        ActiveRecording = CreateGhostTrack(_course.CourseId, DronePresetId, Format);
        ActiveRecording.Samples.Add(new GhostSample(0f, startPos, startOrientation));
        _activeGhostAccumulator = 0f;

        if (Format == RaceFormat.RollingHotlap)
        {
            _currentLapRecording = ActiveRecording;
            _lapGhostAccumulator = 0f;
        }
        else
        {
            StartFreshLapGhost(startPos, startOrientation);
        }
    }

    private void StartFreshHotlapRecording(Vector3 startPos, Quaternion startOrientation)
    {
        if (_course is null)
        {
            return;
        }

        ActiveRecording = CreateGhostTrack(_course.CourseId, DronePresetId, RaceFormat.RollingHotlap);
        ActiveRecording.Samples.Add(new GhostSample(0f, startPos, startOrientation));
        _currentLapRecording = ActiveRecording;
        _activeGhostAccumulator = 0f;
        _lapGhostAccumulator = 0f;
    }

    private void StartFreshLapGhost(Vector3 startPos, Quaternion startOrientation)
    {
        if (_course is null)
        {
            return;
        }

        _currentLapRecording = CreateGhostTrack(_course.CourseId, DronePresetId, RaceFormat.RollingHotlap);
        _currentLapRecording.Samples.Add(new GhostSample(0f, startPos, startOrientation));
        _lapGhostAccumulator = 0f;
    }

    private static GhostTrack CreateGhostTrack(string courseId, string dronePresetId, RaceFormat format) =>
        new()
        {
            CourseId = courseId,
            DronePresetId = dronePresetId,
            Format = format,
            TotalTimeSec = 0f,
            SampleIntervalSec = GhostSampleIntervalSec,
            Samples = new List<GhostSample>(),
        };

    private static void AppendGhostSamples(
        GhostTrack? track,
        ref float accumulator,
        float stepStartTimeSec,
        float stepDt,
        Vector3 startPos,
        Vector3 endPos,
        Quaternion orientation)
    {
        if (track is null || stepDt <= 0f)
        {
            return;
        }

        float prevAccum = accumulator;
        accumulator += stepDt;

        while (accumulator >= GhostSampleIntervalSec)
        {
            float timeIntoStep = GhostSampleIntervalSec - prevAccum;
            float alpha = Math.Clamp(timeIntoStep / stepDt, 0f, 1f);
            float sampleTime = stepStartTimeSec + timeIntoStep;
            Vector3 samplePos = Vector3.Lerp(startPos, endPos, alpha);

            track.Samples.Add(new GhostSample(sampleTime, samplePos, orientation));

            accumulator -= GhostSampleIntervalSec;
            prevAccum -= GhostSampleIntervalSec;
        }

        track.TotalTimeSec = stepStartTimeSec + stepDt;
    }

    private static void FinalizeGhostAt(GhostTrack? track, float endTimeSec, Vector3 endPos, Quaternion orientation)
    {
        if (track is null)
        {
            return;
        }

        track.TotalTimeSec = endTimeSec;
        if (track.Samples.Count == 0 || endTimeSec > track.Samples[^1].TimeSec + 1e-5f)
        {
            track.Samples.Add(new GhostSample(endTimeSec, endPos, orientation));
        }
    }

    private float? ComputeSplitDelta(int lapGateOrder, float lapTimeSec, float totalTimeSec)
    {
        if (_course is null || _activeReferenceSplits is null || _activeReferenceSplits.Length == 0)
        {
            return null;
        }

        if (Format == RaceFormat.ThreeLapRace && _activeReferenceSplits.Length > _course.Gates.Count)
        {
            int cumulativeIndex = ((CurrentLap - 1) * _course.Gates.Count) + lapGateOrder;
            if (cumulativeIndex >= 0 && cumulativeIndex < _activeReferenceSplits.Length)
            {
                return totalTimeSec - _activeReferenceSplits[cumulativeIndex];
            }

            return null;
        }

        if (lapGateOrder >= 0 && lapGateOrder < _activeReferenceSplits.Length)
        {
            return lapTimeSec - _activeReferenceSplits[lapGateOrder];
        }

        return null;
    }

    private static Quaternion NormalizeOrIdentity(Quaternion q) =>
        q.LengthSquared() > 1e-8f ? Quaternion.Normalize(q) : Quaternion.Identity;
}
