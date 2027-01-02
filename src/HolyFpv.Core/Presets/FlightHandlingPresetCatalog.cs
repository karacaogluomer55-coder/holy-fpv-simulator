using HolyFpv.Core.Physics;

namespace HolyFpv.Core.Presets;

/// <summary>
/// Pilot handling &amp; rate curve preset (rates, throttle curve, Airmode, and max trainer/angle tilt)
/// that can be layered onto any airframe preset without altering its physical weight/thrust specs.
/// </summary>
public sealed record FlightHandlingPreset
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string ShortLabel { get; init; }
    public required string Description { get; init; }
    public FlightMode RecommendedMode { get; init; } = FlightMode.Acro;
    public bool AirmodeEnabled { get; init; } = true;
    public float MaxAngleDeg { get; init; } = 55f;
    public float ThrottleMid { get; init; } = 0.35f;
    public float ThrottleExpo { get; init; } = 0.25f;
    public required RateProfile RateProfile { get; init; }

    /// <summary>
    /// Returns a copy of <paramref name="quad"/> with this preset's rate profile, throttle curve,
    /// Airmode setting, and max angle limit applied.
    /// </summary>
    public QuadParameters ApplyTo(QuadParameters quad)
    {
        ArgumentNullException.ThrowIfNull(quad);

        return quad with
        {
            RateProfile = RateProfile,
            ThrottleMid = ThrottleMid,
            ThrottleExpo = ThrottleExpo,
            AirmodeEnabled = AirmodeEnabled,
            MaxAngleDeg = MaxAngleDeg,
        };
    }
}

/// <summary>
/// Curated flight handling presets tuned for Freestyle Flow, Juicy/SBANG, Race Locked,
/// Cinematic Smooth, and Beginner Acro Trainer flying.
/// </summary>
public static class FlightHandlingPresetCatalog
{
    public const string FreestyleFlowId = "freestyle_flow";
    public const string JuicySbangId = "juicy_sbang";
    public const string RaceLockedId = "race_locked";
    public const string CinematicSmoothId = "cinematic_smooth";
    public const string BeginnerTrainerId = "beginner_trainer";

    public static FlightHandlingPreset FreestyleFlow => new()
    {
        Id = FreestyleFlowId,
        Name = "Freestyle Flow",
        ShortLabel = "FLOW",
        Description = "Balanced Actual rates (180/670/0.55) with smooth mid-throttle resolution for flowing bando freestyle.",
        RecommendedMode = FlightMode.Acro,
        AirmodeEnabled = true,
        MaxAngleDeg = 55f,
        ThrottleMid = 0.35f,
        ThrottleExpo = 0.25f,
        RateProfile = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(180f, 670f, 0.55f),
            ActualPitch = new ActualAxisRates(180f, 670f, 0.55f),
            ActualYaw = new ActualAxisRates(160f, 540f, 0.45f),
        },
    };

    public static FlightHandlingPreset JuicySbang => new()
    {
        Id = JuicySbangId,
        Name = "Juicy / SBANG",
        ShortLabel = "SBANG",
        Description = "High-authority snappy Actual rates (240/920/0.45) built for rapid flicks, inverted yaw spins, and SBANG lines.",
        RecommendedMode = FlightMode.Acro,
        AirmodeEnabled = true,
        MaxAngleDeg = 65f,
        ThrottleMid = 0.38f,
        ThrottleExpo = 0.15f,
        RateProfile = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(240f, 920f, 0.45f),
            ActualPitch = new ActualAxisRates(240f, 920f, 0.45f),
            ActualYaw = new ActualAxisRates(210f, 740f, 0.40f),
        },
    };

    public static FlightHandlingPreset RaceLocked => new()
    {
        Id = RaceLockedId,
        Name = "Race Locked",
        ShortLabel = "RACE",
        Description = "Linear, locked-in Actual rates (210/760/0.40) and crisp throttle response for tight gate apexes.",
        RecommendedMode = FlightMode.Acro,
        AirmodeEnabled = true,
        MaxAngleDeg = 65f,
        ThrottleMid = 0.42f,
        ThrottleExpo = 0.10f,
        RateProfile = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(210f, 760f, 0.40f),
            ActualPitch = new ActualAxisRates(210f, 760f, 0.40f),
            ActualYaw = new ActualAxisRates(190f, 620f, 0.35f),
        },
    };

    public static FlightHandlingPreset CinematicSmooth => new()
    {
        Id = CinematicSmoothId,
        Name = "Cinematic Smooth",
        ShortLabel = "CINE",
        Description = "Low center sensitivity and high expo (100/420/0.68) with soft hover throttle for silky tracking shots.",
        RecommendedMode = FlightMode.Acro,
        AirmodeEnabled = true,
        MaxAngleDeg = 45f,
        ThrottleMid = 0.32f,
        ThrottleExpo = 0.40f,
        RateProfile = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(100f, 420f, 0.68f),
            ActualPitch = new ActualAxisRates(100f, 420f, 0.68f),
            ActualYaw = new ActualAxisRates(90f, 340f, 0.60f),
        },
    };

    public static FlightHandlingPreset BeginnerTrainer => new()
    {
        Id = BeginnerTrainerId,
        Name = "Beginner Trainer",
        ShortLabel = "TRAINER",
        Description = "Gentle Acro Trainer setup (120/480/0.62, 45° tilt ceiling) — true Acro feel without accidental flips.",
        RecommendedMode = FlightMode.AcroTrainer,
        AirmodeEnabled = true,
        MaxAngleDeg = 45f,
        ThrottleMid = 0.35f,
        ThrottleExpo = 0.35f,
        RateProfile = new RateProfile
        {
            Type = RateType.Actual,
            ActualRoll = new ActualAxisRates(120f, 480f, 0.62f),
            ActualPitch = new ActualAxisRates(120f, 480f, 0.62f),
            ActualYaw = new ActualAxisRates(110f, 380f, 0.55f),
        },
    };

    public static IReadOnlyList<FlightHandlingPreset> GetAll() =>
    [
        FreestyleFlow,
        JuicySbang,
        RaceLocked,
        CinematicSmooth,
        BeginnerTrainer,
    ];

    public static FlightHandlingPreset? GetById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        string trimmed = id.Trim();
        if (string.Equals(trimmed, FreestyleFlowId, StringComparison.OrdinalIgnoreCase))
        {
            return FreestyleFlow;
        }

        if (string.Equals(trimmed, JuicySbangId, StringComparison.OrdinalIgnoreCase))
        {
            return JuicySbang;
        }

        if (string.Equals(trimmed, RaceLockedId, StringComparison.OrdinalIgnoreCase))
        {
            return RaceLocked;
        }

        if (string.Equals(trimmed, CinematicSmoothId, StringComparison.OrdinalIgnoreCase))
        {
            return CinematicSmooth;
        }

        if (string.Equals(trimmed, BeginnerTrainerId, StringComparison.OrdinalIgnoreCase))
        {
            return BeginnerTrainer;
        }

        return null;
    }
}
