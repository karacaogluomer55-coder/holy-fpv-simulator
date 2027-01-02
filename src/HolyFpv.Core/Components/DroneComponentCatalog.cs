using System.Numerics;

namespace HolyFpv.Core.Components;

/// <summary>
/// Canonical catalog of all 23 real-world FPV drone hardware components across 6 modular slots:
/// 4 Frames, 3 FC+ESC Stacks, 5 Brushless Motors, 4 Propellers, 4 Batteries, and 3 Camera/VTX modules.
/// </summary>
public static class DroneComponentCatalog
{
    // Frame IDs (4)
    public const string FrameFreestyle5InId = "frame_freestyle_5in";
    public const string FrameRace5InId = "frame_race_5in";
    public const string FrameCinewhoop35InId = "frame_cinewhoop_35in";
    public const string FrameLongRange7InId = "frame_longrange_7in";

    // FC + 4-in-1 ESC Stack IDs (3)
    public const string StackF755A30x30Id = "stack_f7_55a_30x30";
    public const string StackH765ARaceId = "stack_h7_65a_race";
    public const string StackF440A20x20Id = "stack_f4_40a_20x20";

    // Brushless Motor IDs (5)
    public const string Motor22071950KvId = "motor_2207_1950kv";
    public const string Motor23061750KvId = "motor_2306_1750kv";
    public const string Motor22072450KvId = "motor_2207_2450kv";
    public const string Motor14043800KvId = "motor_1404_3800kv";
    public const string Motor28061300KvId = "motor_2806_1300kv";

    // Propeller IDs (4)
    public const string Prop51433BId = "prop_5143_3b";
    public const string Prop51493BRaceId = "prop_5149_3b_race";
    public const string Prop35255BCineId = "prop_3525_5b_cine";
    public const string Prop70403BLrId = "prop_7040_3b_lr";

    // Battery IDs (4)
    public const string Battery6S1300Id = "bat_6s_1300";
    public const string Battery6S1100Id = "bat_6s_1100";
    public const string Battery4S850Id = "bat_4s_850";
    public const string Battery6S2600LiIonId = "bat_6s_2600_liion";

    // Camera & VTX IDs (3)
    public const string CamAnalog1200TvlId = "cam_analog_1200tvl";
    public const string CamRaceMicroId = "cam_race_micro";
    public const string CamHdActionId = "cam_hd_action";

    // Canonical defaults (5" Freestyle 6S)
    public const string DefaultFrameId = FrameFreestyle5InId;
    public const string DefaultStackId = StackF755A30x30Id;
    public const string DefaultMotorId = Motor22071950KvId;
    public const string DefaultPropId = Prop51433BId;
    public const string DefaultBatteryId = Battery6S1300Id;
    public const string DefaultCameraVtxId = CamAnalog1200TvlId;

    public static IReadOnlyList<DroneFrameSpec> Frames { get; } =
    [
        new()
        {
            Id = FrameFreestyle5InId,
            Name = "5\" Freestyle True-X",
            ShortName = "5\" True-X",
            Description = "Heavy-duty 5mm 3K carbon true-X bando frame with CNC aluminum camera cages and top-mount battery deck.",
            ModelPath = "res://Assets/Models/DroneParts/part_frame_freestyle_5in.glb",
            MassKg = 0.120f,
            ArmLengthM = 0.115f,
            WheelbaseMm = 225,
            PropSizeInches = 5.0f,
            DragCoeffBody = new Vector3(0.065f, 0.140f, 0.060f),
            StackMountY = -0.010f,
            BatteryMountY = 0.0195f,
            CameraMountZ = -0.064f,
            CameraMountY = 0.002f,
            VtxMountZ = 0.058f,
            VtxMountY = 0.004f,
            MotorMountY = -0.0075f,
            IsDucted = false,
            RecommendedMaxPropInches = 5.2f,
        },
        new()
        {
            Id = FrameRace5InId,
            Name = "5\" Ultralight Race X",
            ShortName = "5\" Race X",
            Description = "Featherweight 78g carbon racing chassis with slim edge-stiffened arms and low-drag motorsport profile.",
            ModelPath = "res://Assets/Models/DroneParts/part_frame_race_5in.glb",
            MassKg = 0.078f,
            ArmLengthM = 0.110f,
            WheelbaseMm = 210,
            PropSizeInches = 5.0f,
            DragCoeffBody = new Vector3(0.054f, 0.118f, 0.048f),
            StackMountY = -0.006f,
            BatteryMountY = 0.0195f,
            CameraMountZ = -0.054f,
            CameraMountY = 0.006f,
            VtxMountZ = 0.048f,
            VtxMountY = 0.005f,
            MotorMountY = -0.0035f,
            IsDucted = false,
            RecommendedMaxPropInches = 5.2f,
        },
        new()
        {
            Id = FrameCinewhoop35InId,
            Name = "3.5\" Ducted Cinewhoop",
            ShortName = "3.5\" Ducted",
            Description = "Compact 155mm carbon sandwich frame with 4 full-wrap protective prop ducts for tight indoor proximity flights.",
            ModelPath = "res://Assets/Models/DroneParts/part_frame_cinewhoop_35in.glb",
            MassKg = 0.092f,
            ArmLengthM = 0.075f,
            WheelbaseMm = 155,
            PropSizeInches = 3.5f,
            DragCoeffBody = new Vector3(0.085f, 0.160f, 0.080f),
            StackMountY = -0.0045f,
            BatteryMountY = 0.0185f,
            CameraMountZ = -0.050f,
            CameraMountY = 0.006f,
            VtxMountZ = 0.044f,
            VtxMountY = 0.005f,
            MotorMountY = -0.0025f,
            IsDucted = true,
            RecommendedMaxPropInches = 3.6f,
        },
        new()
        {
            Id = FrameLongRange7InId,
            Name = "7\" Deadcat Long-Range",
            ShortName = "7\" Deadcat",
            Description = "Elongated 310mm carbon deadcat cruiser chassis with 6mm rigid arms, spacious Li-Ion deck, and rear GPS mast.",
            ModelPath = "res://Assets/Models/DroneParts/part_frame_longrange_7in.glb",
            MassKg = 0.168f,
            ArmLengthM = 0.162f,
            WheelbaseMm = 310,
            PropSizeInches = 7.0f,
            DragCoeffBody = new Vector3(0.072f, 0.155f, 0.066f),
            StackMountY = -0.011f,
            BatteryMountY = 0.0195f,
            CameraMountZ = -0.088f,
            CameraMountY = 0.003f,
            VtxMountZ = 0.080f,
            VtxMountY = 0.004f,
            MotorMountY = -0.007f,
            IsDucted = false,
            RecommendedMaxPropInches = 7.2f,
        },
    ];

    public static IReadOnlyList<FcEscStackSpec> Stacks { get; } =
    [
        new()
        {
            Id = StackF755A30x30Id,
            Name = "F722 + 55A BLHeli_32 (30×30)",
            ShortName = "F722 55A",
            Description = "All-around 30×30 freestyle stack with STM32F722 MCU, 55A 4-in-1 ESC, low-ESR capacitor, and clean gyro filtering.",
            ModelPath = "res://Assets/Models/DroneParts/part_stack_f7_55a.glb",
            MassKg = 0.022f,
            MountSizeMm = 30,
            EscCurrentRatingA = 55,
            DTermCutoffHz = 90f,
            PidAuthorityScale = 1.00f,
            MotorResponseScale = 1.00f,
        },
        new()
        {
            Id = StackH765ARaceId,
            Name = "H743 + 65A Race Pro (30×30)",
            ShortName = "H743 65A",
            Description = "480MHz H743 dual-gyro flight controller paired with 65A high-frequency racing ESC for razor-sharp throttle transient response.",
            ModelPath = "res://Assets/Models/DroneParts/part_stack_h7_65a.glb",
            MassKg = 0.024f,
            MountSizeMm = 30,
            EscCurrentRatingA = 65,
            DTermCutoffHz = 110f,
            PidAuthorityScale = 1.08f,
            MotorResponseScale = 0.90f,
        },
        new()
        {
            Id = StackF440A20x20Id,
            Name = "F405 + 40A Micro AIO (20×20)",
            ShortName = "F405 40A",
            Description = "Ultralight 13g 20×20 micro stack ideal for 3.5\" cinewhoops and featherweight builds with smooth D-term filtering.",
            ModelPath = "res://Assets/Models/DroneParts/part_stack_f4_40a.glb",
            MassKg = 0.013f,
            MountSizeMm = 20,
            EscCurrentRatingA = 40,
            DTermCutoffHz = 75f,
            PidAuthorityScale = 0.95f,
            MotorResponseScale = 1.06f,
        },
    ];

    public static IReadOnlyList<MotorSpec> Motors { get; } =
    [
        new()
        {
            Id = Motor22071950KvId,
            Name = "2207 1950KV Freestyle",
            ShortName = "2207 1950KV",
            Description = "Balanced 6S freestyle powerhouse with linear mid-throttle control and snappy top-end punch.",
            ModelPath = "res://Assets/Models/DroneParts/part_motor_2207_1950kv.glb",
            StatorLabel = "2207",
            Kv = 1950,
            MassPerMotorKg = 0.033f,
            BaseThrustScale = 1.00f,
            MaxRpm6S = 43500f,
            MaxRpm4S = 29500f,
            TauUpSec = 0.022f,
            TauDownSec = 0.035f,
            YawTorqueCoeff = 0.016f,
            SoundPitchScale = 1.00f,
            PropSeatHeightM = 0.0195f,
        },
        new()
        {
            Id = Motor23061750KvId,
            Name = "2306 1750KV Juicy Smooth",
            ShortName = "2306 1750KV",
            Description = "Wide-stator 2306 low-KV freestyle motor tuned for buttery bottom-end torque and silky SBANG/juicy lines.",
            ModelPath = "res://Assets/Models/DroneParts/part_motor_2306_1750kv.glb",
            StatorLabel = "2306",
            Kv = 1750,
            MassPerMotorKg = 0.032f,
            BaseThrustScale = 0.94f,
            MaxRpm6S = 39200f,
            MaxRpm4S = 26500f,
            TauUpSec = 0.020f,
            TauDownSec = 0.033f,
            YawTorqueCoeff = 0.017f,
            SoundPitchScale = 0.92f,
            PropSeatHeightM = 0.0185f,
        },
        new()
        {
            Id = Motor22072450KvId,
            Name = "2207 2450KV High-KV Screamer",
            ShortName = "2207 2450KV",
            Description = "Aggressive high-KV racing stator delivering explosive corner exits and blistering straightaway velocity.",
            ModelPath = "res://Assets/Models/DroneParts/part_motor_2207_2450kv.glb",
            StatorLabel = "2207",
            Kv = 2450,
            MassPerMotorKg = 0.034f,
            BaseThrustScale = 1.14f,
            MaxRpm6S = 52000f,
            MaxRpm4S = 36500f,
            TauUpSec = 0.018f,
            TauDownSec = 0.030f,
            YawTorqueCoeff = 0.018f,
            SoundPitchScale = 1.18f,
            PropSeatHeightM = 0.0198f,
        },
        new()
        {
            Id = Motor14043800KvId,
            Name = "1404 3800KV Cinewhoop",
            ShortName = "1404 3800KV",
            Description = "Featherweight 10g 4S micro pancake motor engineered for smooth 3.5\" ducted cinewhoop cruising.",
            ModelPath = "res://Assets/Models/DroneParts/part_motor_1404_3800kv.glb",
            StatorLabel = "1404",
            Kv = 3800,
            MassPerMotorKg = 0.010f,
            BaseThrustScale = 0.56f,
            MaxRpm6S = 54000f,
            MaxRpm4S = 48000f,
            TauUpSec = 0.025f,
            TauDownSec = 0.038f,
            YawTorqueCoeff = 0.013f,
            SoundPitchScale = 1.38f,
            PropSeatHeightM = 0.0125f,
        },
        new()
        {
            Id = Motor28061300KvId,
            Name = "2806.5 1300KV Long-Range",
            ShortName = "2806.5 1300KV",
            Description = "High-torque wide-bell 7\" long-range motor optimized for efficient heavy-swing 7-inch propellers on 6S packs.",
            ModelPath = "res://Assets/Models/DroneParts/part_motor_2806_1300kv.glb",
            StatorLabel = "2806.5",
            Kv = 1300,
            MassPerMotorKg = 0.046f,
            BaseThrustScale = 0.92f,
            MaxRpm6S = 29500f,
            MaxRpm4S = 20000f,
            TauUpSec = 0.028f,
            TauDownSec = 0.044f,
            YawTorqueCoeff = 0.022f,
            SoundPitchScale = 0.74f,
            PropSeatHeightM = 0.0205f,
        },
    ];

    public static IReadOnlyList<PropellerSpec> Propellers { get; } =
    [
        new()
        {
            Id = Prop51433BId,
            Name = "5.1×4.3×3 Freestyle",
            ShortName = "5.1×4.3×3",
            Description = "Classic 3-blade polycarbonate freestyle prop balancing crisp throttle modulation, corner grip, and low propwash.",
            ModelPath = "res://Assets/Models/DroneParts/part_prop_5143_3b.glb",
            DiameterInches = 5.1f,
            PitchInches = 4.3f,
            BladeCount = 3,
            SetMassKg = 0.015f,
            ThrustMultiplier = 1.00f,
            DragMultiplier = 1.00f,
            PropwashMultiplier = 1.00f,
            TorqueMultiplier = 1.00f,
        },
        new()
        {
            Id = Prop51493BRaceId,
            Name = "5.1×4.9×3 High-Pitch Race",
            ShortName = "5.1×4.9×3",
            Description = "Steep 4.9\" pitch racing tri-blade delivering brutal acceleration and locked-in high-speed gate cornering.",
            ModelPath = "res://Assets/Models/DroneParts/part_prop_5149_3b.glb",
            DiameterInches = 5.1f,
            PitchInches = 4.9f,
            BladeCount = 3,
            SetMassKg = 0.017f,
            ThrustMultiplier = 1.10f,
            DragMultiplier = 1.06f,
            PropwashMultiplier = 0.85f,
            TorqueMultiplier = 1.12f,
        },
        new()
        {
            Id = Prop35255BCineId,
            Name = "3.5×2.5×5 Quiet Cinewhoop",
            ShortName = "3.5×2.5×5",
            Description = "5-blade low-pitch cinewhoop prop maximizing static thrust and smooth low-RPM authority inside 3.5\" ducts.",
            ModelPath = "res://Assets/Models/DroneParts/part_prop_3525_5b.glb",
            DiameterInches = 3.5f,
            PitchInches = 2.5f,
            BladeCount = 5,
            SetMassKg = 0.011f,
            ThrustMultiplier = 0.62f,
            DragMultiplier = 1.18f,
            PropwashMultiplier = 1.25f,
            TorqueMultiplier = 0.82f,
        },
        new()
        {
            Id = Prop70403BLrId,
            Name = "7.0×4.0×3 Long-Range",
            ShortName = "7.0×4.0×3",
            Description = "Large-disk 7-inch carbon-reinforced tri-blade engineered for effortless mountain dives and long endurance cruises.",
            ModelPath = "res://Assets/Models/DroneParts/part_prop_7040_3b.glb",
            DiameterInches = 7.0f,
            PitchInches = 4.0f,
            BladeCount = 3,
            SetMassKg = 0.026f,
            ThrustMultiplier = 1.48f,
            DragMultiplier = 0.92f,
            PropwashMultiplier = 0.88f,
            TorqueMultiplier = 1.35f,
        },
    ];

    public static IReadOnlyList<BatterySpec> Batteries { get; } =
    [
        new()
        {
            Id = Battery6S1300Id,
            Name = "6S 1300mAh 120C LiPo",
            ShortName = "6S 1300mAh",
            Description = "Gold-standard 6S freestyle LiPo pack offering strong burst discharge with balanced weight and 5-7 min sessions.",
            ModelPath = "res://Assets/Models/DroneParts/part_battery_6s_1300.glb",
            CellCount = 6,
            CapacityMah = 1300f,
            MassKg = 0.215f,
            InternalResistanceOhm = 0.018f,
            DischargeRatingC = 120,
        },
        new()
        {
            Id = Battery6S1100Id,
            Name = "6S 1100mAh 150C Race LiPo",
            ShortName = "6S 1100mAh",
            Description = "Ultra-low internal resistance 150C racing pack shaving 37g off AUW for minimal voltage sag during full-throttle laps.",
            ModelPath = "res://Assets/Models/DroneParts/part_battery_6s_1100.glb",
            CellCount = 6,
            CapacityMah = 1100f,
            MassKg = 0.178f,
            InternalResistanceOhm = 0.014f,
            DischargeRatingC = 150,
        },
        new()
        {
            Id = Battery4S850Id,
            Name = "4S 850mAh 95C Cine LiPo",
            ShortName = "4S 850mAh",
            Description = "Compact 98g 4S LiPo tailored for 3.5\" ducted cinewhoops and lightweight proximity builds.",
            ModelPath = "res://Assets/Models/DroneParts/part_battery_4s_850.glb",
            CellCount = 4,
            CapacityMah = 850f,
            MassKg = 0.098f,
            InternalResistanceOhm = 0.024f,
            DischargeRatingC = 95,
        },
        new()
        {
            Id = Battery6S2600LiIonId,
            Name = "6S 2600mAh Li-Ion LR",
            ShortName = "6S 2600 Li-Ion",
            Description = "High-energy-density cylindrical 18650 6S Li-Ion endurance pack built for long-range 7\" cruising.",
            ModelPath = "res://Assets/Models/DroneParts/part_battery_6s_2600.glb",
            CellCount = 6,
            CapacityMah = 2600f,
            MassKg = 0.315f,
            InternalResistanceOhm = 0.028f,
            DischargeRatingC = 15,
        },
    ];

    public static IReadOnlyList<CameraVtxSpec> CamerasVtx { get; } =
    [
        new()
        {
            Id = CamAnalog1200TvlId,
            Name = "Analog 1200TVL + 600mW Lollipop",
            ShortName = "Analog Lollipop",
            Description = "Zero-latency 1200TVL micro FPV cam paired with a 600mW analog VTX and RHCP lollipop antenna.",
            ModelPath = "res://Assets/Models/DroneParts/part_cam_analog_lollipop.glb",
            MassKg = 0.024f,
            DefaultUptiltDeg = 25f,
            DefaultFovDeg = 115f,
            HasActionCam = false,
            IsDigitalStyle = false,
        },
        new()
        {
            Id = CamRaceMicroId,
            Name = "Race Micro 1400TVL + Stubby",
            ShortName = "Race Stubby",
            Description = "Ultralight 18g racing camera and compact stubby antenna set at a steep 40° forward race tilt.",
            ModelPath = "res://Assets/Models/DroneParts/part_cam_race_stubby.glb",
            MassKg = 0.018f,
            DefaultUptiltDeg = 40f,
            DefaultFovDeg = 120f,
            HasActionCam = false,
            IsDigitalStyle = false,
        },
        new()
        {
            Id = CamHdActionId,
            Name = "Digital HD Unit + Action Cam",
            ShortName = "HD + Action Cam",
            Description = "Crisp digital HD air unit with dual antennas plus a top-mounted 4K action camera on a TPU wedge.",
            ModelPath = "res://Assets/Models/DroneParts/part_cam_hd_action.glb",
            MassKg = 0.068f,
            DefaultUptiltDeg = 22f,
            DefaultFovDeg = 118f,
            HasActionCam = true,
            IsDigitalStyle = true,
        },
    ];

    public static int TotalComponentCount =>
        Frames.Count + Stacks.Count + Motors.Count + Propellers.Count + Batteries.Count + CamerasVtx.Count;

    public static DroneFrameSpec GetFrame(string? id) =>
        FindById(Frames, id, static x => x.Id) ?? Frames[0];

    public static FcEscStackSpec GetStack(string? id) =>
        FindById(Stacks, id, static x => x.Id) ?? Stacks[0];

    public static MotorSpec GetMotor(string? id) =>
        FindById(Motors, id, static x => x.Id) ?? Motors[0];

    public static PropellerSpec GetPropeller(string? id) =>
        FindById(Propellers, id, static x => x.Id) ?? Propellers[0];

    public static BatterySpec GetBattery(string? id) =>
        FindById(Batteries, id, static x => x.Id) ?? Batteries[0];

    public static CameraVtxSpec GetCameraVtx(string? id) =>
        FindById(CamerasVtx, id, static x => x.Id) ?? CamerasVtx[0];

    public static DroneFrameSpec? FindFrameById(string? id) =>
        FindById(Frames, id, static x => x.Id);

    public static FcEscStackSpec? FindStackById(string? id) =>
        FindById(Stacks, id, static x => x.Id);

    public static MotorSpec? FindMotorById(string? id) =>
        FindById(Motors, id, static x => x.Id);

    public static PropellerSpec? FindPropellerById(string? id) =>
        FindById(Propellers, id, static x => x.Id);

    public static BatterySpec? FindBatteryById(string? id) =>
        FindById(Batteries, id, static x => x.Id);

    public static CameraVtxSpec? FindCameraVtxById(string? id) =>
        FindById(CamerasVtx, id, static x => x.Id);

    private static T? FindById<T>(IReadOnlyList<T> items, string? id, Func<T, string> idSelector)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        for (int i = 0; i < items.Count; i++)
        {
            if (string.Equals(idSelector(items[i]), id, StringComparison.OrdinalIgnoreCase))
            {
                return items[i];
            }
        }

        return null;
    }
}
