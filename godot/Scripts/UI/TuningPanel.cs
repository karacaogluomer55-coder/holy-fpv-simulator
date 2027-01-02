using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;
using HolyFpv.Core.Components;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Presets;

namespace HolyFpv.Godot.UI;

public readonly record struct SimGameplayOptions(
    bool DamageEnabled,
    bool InfiniteBattery,
    bool RequireManualArm);

/// <summary>
/// Drone Workbench &amp; Betaflight Tuning modal overlay with 6-slot modular custom drone builder,
/// Stock + Custom preset management, Actual/Betaflight Rates, 3-axis PID sliders, Build &amp; Camera settings
/// (with Unranked indicator), and Simulation options. Live-previews hardware changes in real time.
/// </summary>
public partial class TuningPanel : Control
{
    private static readonly Color WorkbenchAmber = Color.FromHtml("#f5a623");

    public event Action<QuadParameters>? PresetApplied;
    public event Action<QuadParameters>? LivePreviewRequested;
    public event Action<SimGameplayOptions>? SimOptionsChanged;
    public event Action<FlightMode>? FlightModeSelected;
    public event Action? Closed;

    private static readonly (FlightMode Mode, string Tag)[] FlightModeChips =
    [
        (FlightMode.Acro, "ACRO"),
        (FlightMode.AcroTrainer, "TRNR"),
        (FlightMode.Horizon, "HRZN"),
        (FlightMode.Angle, "ANGL"),
        (FlightMode.Inverted3D, "3D"),
    ];

    private PresetStore? _presetStore;
    private readonly List<QuadParameters> _presets = new();
    private QuadParameters _workingPreset = DronePresetCatalog.Freestyle5In6S;
    private DroneBuildSpec _workingBuildSpec = DroneBuildSpec.Freestyle5In6S;
    private PidGains _workbenchBasePidGains = DronePresetCatalog.Freestyle5In6S.PidGains;
    private SimGameplayOptions _simOptions = new(DamageEnabled: false, InfiniteBattery: true, RequireManualArm: false);
    private FlightMode _activeFlightMode = FlightMode.Acro;
    private string? _selectedHandlingPresetId;

    // Sidebar UI
    private VBoxContainer? _presetListContainer;
    private LineEdit? _presetNameInput;
    private Button? _renameBtn;
    private Button? _deleteBtn;
    private Button? _resetStockBtn;

    // Header Spec & Warning
    private Label? _selectedTitleLabel;
    private Label? _twrSpec;
    private Label? _weightSpec;
    private Label? _cellSpec;
    private Label? _camSpec;
    private PanelContainer? _unrankedBanner;
    private TabContainer? _tabs;

    // Workbench tab
    private Label? _wbAuwSpec;
    private Label? _wbTwrSpec;
    private Label? _wbHoverSpec;
    private Label? _wbFlightMinSpec;
    private Label? _wbKvPropSpec;
    private PanelContainer? _wbWarningBanner;
    private Label? _wbWarningLabel;
    private Label? _wbFrameSpecLabel;
    private Label? _wbStackSpecLabel;
    private Label? _wbMotorSpecLabel;
    private Label? _wbPropSpecLabel;
    private Label? _wbBatterySpecLabel;
    private Label? _wbCameraSpecLabel;
    private readonly List<(string Id, Button Btn)> _wbFrameButtons = new();
    private readonly List<(string Id, Button Btn)> _wbStackButtons = new();
    private readonly List<(string Id, Button Btn)> _wbMotorButtons = new();
    private readonly List<(string Id, Button Btn)> _wbPropButtons = new();
    private readonly List<(string Id, Button Btn)> _wbBatteryButtons = new();
    private readonly List<(string Id, Button Btn)> _wbCameraButtons = new();

    // Rates tab
    private readonly List<(FlightHandlingPreset Preset, Button Btn)> _handlingPresetButtons = new();
    private readonly List<(FlightMode Mode, Button Btn)> _flightModeButtons = new();
    private Label? _handlingPresetDescLabel;
    private CheckButton? _airmodeToggle;
    private HSlider? _throttleMidSlider;
    private Label? _throttleMidValueLabel;
    private HSlider? _throttleExpoSlider;
    private Label? _throttleExpoValueLabel;

    private Button? _actualRateChip;
    private Button? _bfRateChip;
    private VBoxContainer? _actualRatesBox;
    private VBoxContainer? _bfRatesBox;

    private HSlider? _actRollCenter, _actRollMax, _actRollExpo;
    private HSlider? _actPitchCenter, _actPitchMax, _actPitchExpo;
    private HSlider? _actYawCenter, _actYawMax, _actYawExpo;

    private HSlider? _bfRollRc, _bfRollSuper, _bfRollExpo;
    private HSlider? _bfPitchRc, _bfPitchSuper, _bfPitchExpo;
    private HSlider? _bfYawRc, _bfYawSuper, _bfYawExpo;

    // PID tab
    private HSlider? _pidRollP, _pidRollI, _pidRollD;
    private HSlider? _pidPitchP, _pidPitchI, _pidPitchD;
    private HSlider? _pidYawP, _pidYawI, _pidYawD;

    // Build & Camera tab
    private HSlider? _weightScaleSlider;
    private HSlider? _thrustScaleSlider;
    private HSlider? _camTiltSlider;
    private HSlider? _camFovSlider;

    // Sim options tab
    private CheckButton? _damageToggle;
    private CheckButton? _infiniteBatteryToggle;
    private CheckButton? _manualArmToggle;

    private bool _suppressUiEvents;
    private bool _built;

    public QuadParameters ActivePreset => _workingPreset;

    public DroneBuildSpec WorkingBuildSpec => _workingBuildSpec;

    public SimGameplayOptions CurrentSimOptions => _simOptions;

    public FlightMode ActiveFlightMode => _activeFlightMode;

    public IReadOnlyList<QuadParameters> AvailablePresets => _presets;

    public override void _Ready()
    {
        EnsureBuilt();
    }

    public void Initialize(PresetStore store, QuadParameters initialPreset, SimGameplayOptions options)
    {
        EnsureBuilt();
        _presetStore = store;
        _simOptions = options;
        ReloadPresetsFromStore(initialPreset.Id);
        SyncSimOptionControls();
    }

    public void OpenWith(QuadParameters currentPreset, SimGameplayOptions options)
    {
        EnsureBuilt();
        _simOptions = options;
        ReloadPresetsFromStore(currentPreset.Id);
        _workingPreset = currentPreset;
        _workingBuildSpec = ResolveBuildSpec(_workingPreset);
        CaptureBasePidGainsFromCurrentPreset();
        SyncControlsFromWorkingPreset();
        SyncSimOptionControls();
    }

    public void SelectTab(int tabIndex)
    {
        EnsureBuilt();
        if (_tabs is not null && tabIndex >= 0 && tabIndex < _tabs.GetTabCount())
        {
            _tabs.CurrentTab = tabIndex;
        }
    }

    public void ApplyWorkbenchBuild(DroneBuildSpec spec, bool applyCameraDefaults = false)
    {
        ArgumentNullException.ThrowIfNull(spec);
        EnsureBuilt();
        ApplyWorkbenchSpecChange(spec, applyCameraDefaults);
    }

    public void SetActiveFlightMode(FlightMode mode)
    {
        EnsureBuilt();
        _activeFlightMode = mode;
        SyncFlightModeButtons();
    }

    public void SetSelectedHandlingPresetId(string? presetId)
    {
        EnsureBuilt();
        _selectedHandlingPresetId = presetId;
        SyncHandlingPresetButtons();
    }

    public void SyncAirmode(bool enabled)
    {
        EnsureBuilt();
        _workingPreset = _workingPreset with { AirmodeEnabled = enabled };
        _suppressUiEvents = true;
        if (_airmodeToggle is not null)
        {
            _airmodeToggle.ButtonPressed = enabled;
            _airmodeToggle.Text = enabled ? "AIRMODE: ON" : "AIRMODE: OFF";
        }

        _suppressUiEvents = false;
    }

    public bool IsCurrentPresetRankedStock()
    {
        QuadParameters? stock = DronePresetCatalog.GetStockById(_workingPreset.Id);
        if (stock is null || !_workingPreset.IsStock)
        {
            return false;
        }

        return !_workingPreset.HasCustomPhysicsModifications(stock);
    }

    private void ReloadPresetsFromStore(string selectId)
    {
        _presets.Clear();
        if (_presetStore is not null)
        {
            _presets.AddRange(_presetStore.ListAll());
        }
        else
        {
            _presets.AddRange(DronePresetCatalog.GetAllStock());
        }

        QuadParameters? match = _presets.Find(p => string.Equals(p.Id, selectId, StringComparison.OrdinalIgnoreCase));
        _workingPreset = match ?? (_presets.Count > 0 ? _presets[0] : DronePresetCatalog.Freestyle5In6S);
        _workingBuildSpec = ResolveBuildSpec(_workingPreset);
        CaptureBasePidGainsFromCurrentPreset();

        RebuildPresetListButtons();
        SyncControlsFromWorkingPreset();
    }

    private void RebuildPresetListButtons()
    {
        if (_presetListContainer is null)
        {
            return;
        }

        foreach (Node child in _presetListContainer.GetChildren())
        {
            child.QueueFree();
        }

        foreach (QuadParameters preset in _presets)
        {
            bool selected = string.Equals(preset.Id, _workingPreset.Id, StringComparison.OrdinalIgnoreCase);
            string tag = preset.IsStock ? "[STOCK]" : "[CUSTOM]";
            QuadParameters captured = preset;
            var btn = BmwMotorsportStyle.CreateSelectableChip(
                $"{preset.Name}  {tag}",
                selected,
                () => SelectPreset(captured),
                40f);
            btn.Alignment = HorizontalAlignment.Left;
            btn.AddThemeFontSizeOverride("font_size", 13);
            btn.ClipText = true;
            _presetListContainer.AddChild(btn);
        }
    }

    private void SelectPreset(QuadParameters preset)
    {
        _workingPreset = preset;
        _workingBuildSpec = ResolveBuildSpec(_workingPreset);
        CaptureBasePidGainsFromCurrentPreset();
        RebuildPresetListButtons();
        SyncControlsFromWorkingPreset();
        PresetApplied?.Invoke(_workingPreset);
    }

    private void SaveWorkingPresetToStore()
    {
        if (_presetStore is null)
        {
            return;
        }

        try
        {
            _workingPreset = _presetStore.SaveCustom(_workingPreset);
            int idx = _presets.FindIndex(p => string.Equals(p.Id, _workingPreset.Id, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                _presets[idx] = _workingPreset;
            }
            else
            {
                _presets.Add(_workingPreset);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            GD.PushWarning($"TuningPanel: Could not persist preset ({ex.Message}).");
        }
    }

    private void OnSaveAsCustom()
    {
        if (_presetStore is null)
        {
            return;
        }

        string rawName = _presetNameInput?.Text.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(rawName)
            || string.Equals(rawName, _workingPreset.Name, StringComparison.OrdinalIgnoreCase))
        {
            rawName = $"{_workingPreset.Name} Custom";
        }

        string customId = $"custom_{DateTime.UtcNow:yyyyMMddHHmmssfff}";
        QuadParameters custom = _workingPreset with
        {
            Id = customId,
            Name = rawName,
            IsStock = false,
            BuildSpec = _workingBuildSpec,
        };

        try
        {
            _workingPreset = _presetStore.SaveCustom(custom);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"TuningPanel: Could not save custom preset ({ex.Message}).");
            _workingPreset = custom;
        }

        ReloadPresetsFromStore(_workingPreset.Id);
        PresetApplied?.Invoke(_workingPreset);
    }

    private void OnRenameCustom()
    {
        if (_presetStore is null || _workingPreset.IsStock)
        {
            return;
        }

        string newName = _presetNameInput?.Text.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(newName))
        {
            return;
        }

        try
        {
            _workingPreset = _presetStore.RenameCustom(_workingPreset.Id, newName);
            ReloadPresetsFromStore(_workingPreset.Id);
            PresetApplied?.Invoke(_workingPreset);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException)
        {
            GD.PushWarning($"TuningPanel: Rename failed ({ex.Message}).");
        }
    }

    private void OnDeleteCustom()
    {
        if (_presetStore is null || _workingPreset.IsStock)
        {
            return;
        }

        try
        {
            _presetStore.DeleteCustom(_workingPreset.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            GD.PushWarning($"TuningPanel: Delete failed ({ex.Message}).");
        }

        ReloadPresetsFromStore(DronePresetCatalog.Freestyle5In6SId);
        PresetApplied?.Invoke(_workingPreset);
    }

    private void OnResetToStock()
    {
        QuadParameters? stock = DronePresetCatalog.GetStockById(_workingPreset.Id);
        if (stock is null)
        {
            return;
        }

        if (_presetStore is not null)
        {
            try
            {
                _workingPreset = _presetStore.ResetStock(stock.Id);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                GD.PushWarning($"TuningPanel: ResetStock IO error ({ex.Message}).");
                _workingPreset = stock;
            }
        }
        else
        {
            _workingPreset = stock;
        }

        ReloadPresetsFromStore(_workingPreset.Id);
        PresetApplied?.Invoke(_workingPreset);
    }

    public void SaveCurrentChanges()
    {
        SaveWorkingPresetToStore();
    }

    private void ApplyAndClose()
    {
        SaveWorkingPresetToStore();
        PresetApplied?.Invoke(_workingPreset);
        SimOptionsChanged?.Invoke(_simOptions);
        Closed?.Invoke();
    }

    private void SyncControlsFromWorkingPreset()
    {
        _suppressUiEvents = true;

        _selectedTitleLabel!.Text = _workingPreset.Name.ToUpperInvariant();
        _presetNameInput!.Text = _workingPreset.Name;
        _renameBtn!.Disabled = _workingPreset.IsStock;
        _deleteBtn!.Disabled = _workingPreset.IsStock;
        _resetStockBtn!.Disabled = DronePresetCatalog.GetStockById(_workingPreset.Id) is null;

        RateProfile rp = _workingPreset.RateProfile;
        bool isActual = rp.Type == RateType.Actual;
        BmwMotorsportStyle.ApplyChipSelectedStyle(_actualRateChip!, isActual);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_bfRateChip!, !isActual);
        _actualRatesBox!.Visible = isActual;
        _bfRatesBox!.Visible = !isActual;

        _actRollCenter!.Value = rp.ActualRoll.CenterSensitivityDegPerSec;
        _actRollMax!.Value = rp.ActualRoll.MaxRateDegPerSec;
        _actRollExpo!.Value = rp.ActualRoll.Expo;
        _actPitchCenter!.Value = rp.ActualPitch.CenterSensitivityDegPerSec;
        _actPitchMax!.Value = rp.ActualPitch.MaxRateDegPerSec;
        _actPitchExpo!.Value = rp.ActualPitch.Expo;
        _actYawCenter!.Value = rp.ActualYaw.CenterSensitivityDegPerSec;
        _actYawMax!.Value = rp.ActualYaw.MaxRateDegPerSec;
        _actYawExpo!.Value = rp.ActualYaw.Expo;

        _bfRollRc!.Value = rp.BetaflightRoll.RcRate;
        _bfRollSuper!.Value = rp.BetaflightRoll.SuperRate;
        _bfRollExpo!.Value = rp.BetaflightRoll.RcExpo;
        _bfPitchRc!.Value = rp.BetaflightPitch.RcRate;
        _bfPitchSuper!.Value = rp.BetaflightPitch.SuperRate;
        _bfPitchExpo!.Value = rp.BetaflightPitch.RcExpo;
        _bfYawRc!.Value = rp.BetaflightYaw.RcRate;
        _bfYawSuper!.Value = rp.BetaflightYaw.SuperRate;
        _bfYawExpo!.Value = rp.BetaflightYaw.RcExpo;

        PidGains pid = _workingPreset.PidGains;
        _pidRollP!.Value = pid.Roll.P;
        _pidRollI!.Value = pid.Roll.I;
        _pidRollD!.Value = pid.Roll.D;
        _pidPitchP!.Value = pid.Pitch.P;
        _pidPitchI!.Value = pid.Pitch.I;
        _pidPitchD!.Value = pid.Pitch.D;
        _pidYawP!.Value = pid.Yaw.P;
        _pidYawI!.Value = pid.Yaw.I;
        _pidYawD!.Value = pid.Yaw.D;

        _weightScaleSlider!.Value = _workingPreset.WeightScale;
        _thrustScaleSlider!.Value = _workingPreset.ThrustScale;
        _camTiltSlider!.Value = _workingPreset.CameraUptiltDeg;
        _camFovSlider!.Value = _workingPreset.CameraFovDeg;

        if (_airmodeToggle is not null)
        {
            _airmodeToggle.ButtonPressed = _workingPreset.AirmodeEnabled;
            _airmodeToggle.Text = _workingPreset.AirmodeEnabled ? "AIRMODE: ON" : "AIRMODE: OFF";
        }

        if (_throttleMidSlider is not null && _throttleMidValueLabel is not null)
        {
            float midPct = MathF.Round(Math.Clamp(_workingPreset.ThrottleMid, 0.15f, 0.70f) * 100f);
            _throttleMidSlider.Value = midPct;
            _throttleMidValueLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{midPct:0}%");
        }

        if (_throttleExpoSlider is not null && _throttleExpoValueLabel is not null)
        {
            float expoPct = MathF.Round(Math.Clamp(_workingPreset.ThrottleExpo, 0f, 0.85f) * 100f);
            _throttleExpoSlider.Value = expoPct;
            _throttleExpoValueLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{expoPct:0}%");
        }

        SyncHandlingPresetButtons();
        SyncFlightModeButtons();
        SyncWorkbenchControls();
        UpdateSpecHeaderAndRankedBanner();
        _suppressUiEvents = false;
    }

    private static DroneBuildSpec ResolveBuildSpec(QuadParameters preset)
    {
        if (preset.BuildSpec is not null)
        {
            return preset.BuildSpec;
        }

        if (string.Equals(preset.Id, DronePresetCatalog.Race5In6SId, StringComparison.OrdinalIgnoreCase))
        {
            return DroneBuildSpec.Race5In6S;
        }

        if (string.Equals(preset.Id, DronePresetCatalog.Cinewhoop35In4SId, StringComparison.OrdinalIgnoreCase))
        {
            return DroneBuildSpec.Cinewhoop35In4S;
        }

        if (string.Equals(preset.Id, DronePresetCatalog.LongRange7In6SId, StringComparison.OrdinalIgnoreCase))
        {
            return DroneBuildSpec.LongRange7In6S;
        }

        return DroneBuildSpec.Freestyle5In6S;
    }

    private void CaptureBasePidGainsFromCurrentPreset()
    {
        FcEscStackSpec stack = DroneComponentCatalog.GetStack(_workingBuildSpec.StackId);
        float auth = Math.Clamp(stack.PidAuthorityScale, 0.80f, 1.25f);
        float invAuth = 1f / auth;
        PidGains pid = _workingPreset.PidGains;
        _workbenchBasePidGains = pid with
        {
            Roll = new PidAxisGains(pid.Roll.P * invAuth, pid.Roll.I, pid.Roll.D * invAuth),
            Pitch = new PidAxisGains(pid.Pitch.P * invAuth, pid.Pitch.I, pid.Pitch.D * invAuth),
            Yaw = new PidAxisGains(pid.Yaw.P * invAuth, pid.Yaw.I, pid.Yaw.D),
        };
    }

    private void ApplyWorkbenchSpecChange(DroneBuildSpec newSpec, bool applyCameraDefaults)
    {
        _workingBuildSpec = newSpec;
        QuadParameters baseQuad = _workingPreset with { PidGains = _workbenchBasePidGains };
        QuadParameters assembled = DroneBuildAssembler.ApplyBuildToQuad(baseQuad, _workingBuildSpec);
        if (applyCameraDefaults)
        {
            CameraVtxSpec cam = DroneComponentCatalog.GetCameraVtx(_workingBuildSpec.CameraVtxId);
            assembled = assembled with
            {
                CameraUptiltDeg = cam.DefaultUptiltDeg,
                CameraFovDeg = cam.DefaultFovDeg,
            };
        }

        _workingPreset = assembled;
        SyncControlsFromWorkingPreset();
        LivePreviewRequested?.Invoke(_workingPreset);
    }

    private void SyncWorkbenchControls()
    {
        if (_wbAuwSpec is null)
        {
            return;
        }

        DroneBuildSummary summary = DroneBuildAssembler.ComputeBuildSummary(_workingBuildSpec);
        DroneFrameSpec frame = DroneComponentCatalog.GetFrame(_workingBuildSpec.FrameId);
        FcEscStackSpec stack = DroneComponentCatalog.GetStack(_workingBuildSpec.StackId);
        MotorSpec motor = DroneComponentCatalog.GetMotor(_workingBuildSpec.MotorId);
        PropellerSpec prop = DroneComponentCatalog.GetPropeller(_workingBuildSpec.PropId);
        BatterySpec battery = DroneComponentCatalog.GetBattery(_workingBuildSpec.BatteryId);
        CameraVtxSpec cam = DroneComponentCatalog.GetCameraVtx(_workingBuildSpec.CameraVtxId);

        _wbAuwSpec.Text = string.Create(CultureInfo.InvariantCulture, $"{(summary.TotalMassKg * 1000f):0} G");
        _wbTwrSpec!.Text = string.Create(CultureInfo.InvariantCulture, $"{summary.ThrustToWeightRatio:0.0}:1");
        _wbHoverSpec!.Text = string.Create(CultureInfo.InvariantCulture, $"{summary.EstimatedHoverThrottlePercent:0}%");
        _wbFlightMinSpec!.Text = string.Create(CultureInfo.InvariantCulture, $"{summary.EstimatedFlightMinutes:0.0} MIN");
        _wbKvPropSpec!.Text = string.Create(CultureInfo.InvariantCulture, $"{motor.Kv}KV / {prop.DiameterInches:0.0}\"");

        _wbWarningBanner!.Visible = summary.HasCompatibilityWarning;
        if (summary.HasCompatibilityWarning)
        {
            _wbWarningLabel!.Text = summary.CompatibilityWarning ?? string.Empty;
        }

        string ductTag = frame.IsDucted ? " · Ducted" : string.Empty;
        _wbFrameSpecLabel!.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{frame.WheelbaseMm}mm WB · {(frame.MassKg * 1000f):0}g · Max {frame.RecommendedMaxPropInches:0.0}\" prop{ductTag}");
        _wbStackSpecLabel!.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{stack.MountSizeMm}×{stack.MountSizeMm}mm · {stack.EscCurrentRatingA}A ESC · {(stack.MassKg * 1000f):0}g · D-Term {stack.DTermCutoffHz:0}Hz");
        _wbMotorSpecLabel!.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"4× {motor.StatorLabel} · {motor.Kv}KV · {(4f * motor.MassPerMotorKg * 1000f):0}g set · 6S {(motor.MaxRpm6S / 1000f):0.0}k RPM");
        _wbPropSpecLabel!.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{prop.DiameterInches:0.0}×{prop.PitchInches:0.0}×{prop.BladeCount} · {(prop.SetMassKg * 1000f):0}g set · Thrust ×{prop.ThrustMultiplier:0.00}");
        _wbBatterySpecLabel!.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{battery.CellCount}S · {battery.CapacityMah:0}mAh · {battery.DischargeRatingC}C · {(battery.MassKg * 1000f):0}g");
        string actionTag = cam.HasActionCam ? " · 4K Action Cam" : string.Empty;
        _wbCameraSpecLabel!.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{(cam.MassKg * 1000f):0}g · {cam.DefaultUptiltDeg:0}° tilt / {cam.DefaultFovDeg:0}° FOV{actionTag}");

        SyncPartButtonGroup(_wbFrameButtons, frame.Id);
        SyncPartButtonGroup(_wbStackButtons, stack.Id);
        SyncPartButtonGroup(_wbMotorButtons, motor.Id);
        SyncPartButtonGroup(_wbPropButtons, prop.Id);
        SyncPartButtonGroup(_wbBatteryButtons, battery.Id);
        SyncPartButtonGroup(_wbCameraButtons, cam.Id);
    }

    private static void SyncPartButtonGroup(List<(string Id, Button Btn)> group, string selectedId)
    {
        foreach ((string id, Button btn) in group)
        {
            BmwMotorsportStyle.ApplyChipSelectedStyle(
                btn,
                string.Equals(id, selectedId, StringComparison.OrdinalIgnoreCase));
        }
    }

    private void SyncHandlingPresetButtons()
    {
        foreach ((FlightHandlingPreset preset, Button btn) in _handlingPresetButtons)
        {
            bool selected = !string.IsNullOrWhiteSpace(_selectedHandlingPresetId)
                && string.Equals(preset.Id, _selectedHandlingPresetId, StringComparison.OrdinalIgnoreCase);
            BmwMotorsportStyle.ApplyChipSelectedStyle(btn, selected);
        }

        if (_handlingPresetDescLabel is not null)
        {
            FlightHandlingPreset? selectedPreset = FlightHandlingPresetCatalog.GetById(_selectedHandlingPresetId);
            _handlingPresetDescLabel.Text = selectedPreset?.Description
                ?? "Select a quick handling preset to apply tuned Actual rates, throttle curve, Airmode, and max angle.";
        }
    }

    private void SyncFlightModeButtons()
    {
        foreach ((FlightMode mode, Button btn) in _flightModeButtons)
        {
            BmwMotorsportStyle.ApplyChipSelectedStyle(btn, mode == _activeFlightMode);
        }
    }

    private void ApplyHandlingPreset(FlightHandlingPreset preset)
    {
        _selectedHandlingPresetId = preset.Id;
        _workingPreset = preset.ApplyTo(_workingPreset);
        CaptureBasePidGainsFromCurrentPreset();
        SyncControlsFromWorkingPreset();
        PresetApplied?.Invoke(_workingPreset);
    }

    private void SyncSimOptionControls()
    {
        _suppressUiEvents = true;
        _damageToggle!.ButtonPressed = _simOptions.DamageEnabled;
        _infiniteBatteryToggle!.ButtonPressed = _simOptions.InfiniteBattery;
        _manualArmToggle!.ButtonPressed = _simOptions.RequireManualArm;
        _suppressUiEvents = false;
    }

    private void UpdateSpecHeaderAndRankedBanner()
    {
        _twrSpec!.Text = string.Create(CultureInfo.InvariantCulture, $"{_workingPreset.ThrustToWeightRatio:0.0}:1");
        _weightSpec!.Text = string.Create(CultureInfo.InvariantCulture, $"{(_workingPreset.EffectiveMassKg * 1000f):0}G");
        _cellSpec!.Text = string.Create(CultureInfo.InvariantCulture, $"{_workingPreset.CellCount}S {_workingPreset.BatteryCapacityMah:0}MAH");
        _camSpec!.Text = string.Create(CultureInfo.InvariantCulture, $"{_workingPreset.CameraUptiltDeg:0}° / {_workingPreset.CameraFovDeg:0}°");

        _unrankedBanner!.Visible = !IsCurrentPresetRankedStock();
    }

    private void MutatePreset(Func<QuadParameters, QuadParameters> mutator)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        _workingPreset = mutator(_workingPreset);
        UpdateSpecHeaderAndRankedBanner();
        PresetApplied?.Invoke(_workingPreset);
    }

    private void MutatePidPreset(Func<QuadParameters, QuadParameters> mutator)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        _workingPreset = mutator(_workingPreset);
        CaptureBasePidGainsFromCurrentPreset();
        UpdateSpecHeaderAndRankedBanner();
        PresetApplied?.Invoke(_workingPreset);
    }

    private void SetRateType(RateType type)
    {
        MutatePreset(p => p with { RateProfile = p.RateProfile with { Type = type } });
        bool isActual = type == RateType.Actual;
        BmwMotorsportStyle.ApplyChipSelectedStyle(_actualRateChip!, isActual);
        BmwMotorsportStyle.ApplyChipSelectedStyle(_bfRateChip!, !isActual);
        _actualRatesBox!.Visible = isActual;
        _bfRatesBox!.Visible = !isActual;
    }

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        Name = "TuningPanel";
        ProcessMode = ProcessModeEnum.Always;
        BmwMotorsportStyle.SetFullRect(this);
        Theme = BmwMotorsportStyle.GetTheme();

        AddChild(BmwMotorsportStyle.CreateScrimOverlay(new Color(0f, 0f, 0f, 0.56f)));

        var outerMargin = new MarginContainer();
        BmwMotorsportStyle.SetFullRect(outerMargin);
        outerMargin.AddThemeConstantOverride("margin_left", 36);
        outerMargin.AddThemeConstantOverride("margin_right", 36);
        outerMargin.AddThemeConstantOverride("margin_top", 16);
        outerMargin.AddThemeConstantOverride("margin_bottom", 16);
        AddChild(outerMargin);

        var frameCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        frameCol.AddThemeConstantOverride("separation", 0);
        outerMargin.AddChild(frameCol);

        frameCol.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

        var mainCard = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        mainCard.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCardAlpha, BmwMotorsportStyle.BorderHairline, 1, 20, 14));
        frameCol.AddChild(mainCard);

        var cardCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        cardCol.AddThemeConstantOverride("separation", 10);
        mainCard.AddChild(cardCol);

        // Top Bar
        var topRow = new HBoxContainer();
        cardCol.AddChild(topRow);

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titleCol.AddThemeConstantOverride("separation", 2);
        topRow.AddChild(titleCol);
        titleCol.AddChild(BmwMotorsportStyle.CreateHeadingLabel("DRONE WORKBENCH & BETAFLIGHT TUNING", 22, BmwMotorsportStyle.InkWhite));
        _selectedTitleLabel = BmwMotorsportStyle.CreateHeadingLabel("5\" FREESTYLE 6S", 13, BmwMotorsportStyle.MBlueDark);
        titleCol.AddChild(_selectedTitleLabel);

        var closeTopBtn = BmwMotorsportStyle.CreatePrimaryButton("APPLY & CLOSE", ApplyAndClose, 40f);
        closeTopBtn.CustomMinimumSize = new Vector2(180f, 40f);
        closeTopBtn.Alignment = HorizontalAlignment.Center;
        topRow.AddChild(closeTopBtn);

        cardCol.AddChild(new HSeparator());

        // Split Body: Left Preset Sidebar | Right Tabs
        var bodySplit = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        bodySplit.AddThemeConstantOverride("separation", 14);
        cardCol.AddChild(bodySplit);

        // LEFT SIDEBAR
        var sidebarPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(256f, 0f),
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        sidebarPanel.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderStrong, 1, 12, 12));
        bodySplit.AddChild(sidebarPanel);

        var sidebarCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        sidebarCol.AddThemeConstantOverride("separation", 8);
        sidebarPanel.AddChild(sidebarCol);

        sidebarCol.AddChild(BmwMotorsportStyle.CreateHeadingLabel("AIRFRAME PRESETS", 13, BmwMotorsportStyle.BodyText));

        var listScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        sidebarCol.AddChild(listScroll);

        _presetListContainer = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _presetListContainer.AddThemeConstantOverride("separation", 6);
        listScroll.AddChild(_presetListContainer);

        sidebarCol.AddChild(new HSeparator());

        _presetNameInput = new LineEdit
        {
            PlaceholderText = "Custom preset name...",
            CustomMinimumSize = new Vector2(0f, 36f),
        };
        sidebarCol.AddChild(_presetNameInput);

        sidebarCol.AddChild(BmwMotorsportStyle.CreateSecondaryButton("SAVE AS CUSTOM", OnSaveAsCustom, 34f));

        var manageRow = new HBoxContainer();
        manageRow.AddThemeConstantOverride("separation", 6);
        sidebarCol.AddChild(manageRow);

        _renameBtn = BmwMotorsportStyle.CreateSecondaryButton("RENAME", OnRenameCustom, 32f);
        _renameBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _deleteBtn = BmwMotorsportStyle.CreateDangerButton("DELETE", OnDeleteCustom, 32f);
        _deleteBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        manageRow.AddChild(_renameBtn);
        manageRow.AddChild(_deleteBtn);

        _resetStockBtn = BmwMotorsportStyle.CreateSecondaryButton("RESET TO STOCK", OnResetToStock, 32f);
        sidebarCol.AddChild(_resetStockBtn);

        // RIGHT PANE
        var rightCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        rightCol.AddThemeConstantOverride("separation", 7);
        bodySplit.AddChild(rightCol);

        // Spec Strip
        var specRow = new HBoxContainer();
        specRow.AddThemeConstantOverride("separation", 8);
        rightCol.AddChild(specRow);
        specRow.AddChild(BmwMotorsportStyle.CreateSpecCell("TWR", out _twrSpec));
        specRow.AddChild(BmwMotorsportStyle.CreateSpecCell("WEIGHT", out _weightSpec));
        specRow.AddChild(BmwMotorsportStyle.CreateSpecCell("BATTERY", out _cellSpec));
        specRow.AddChild(BmwMotorsportStyle.CreateSpecCell("TILT / FOV", out _camSpec));

        // Unranked Amber Notice Banner
        _unrankedBanner = new PanelContainer { Visible = false };
        _unrankedBanner.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateAccentLeftBox(new Color(0.18f, 0.14f, 0.04f, 1f), BmwMotorsportStyle.SemanticWarning, 14, 8));
        _unrankedBanner.AddChild(BmwMotorsportStyle.CreateHeadingLabel(
            "CUSTOM PHYSICS — TIME TRIAL UNRANKED",
            13,
            BmwMotorsportStyle.SemanticWarning));
        rightCol.AddChild(_unrankedBanner);

        // Tabs (WORKBENCH first!)
        _tabs = new TabContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        rightCol.AddChild(_tabs);

        _tabs.AddChild(BuildWorkbenchTab());
        _tabs.AddChild(BuildRatesTab());
        _tabs.AddChild(BuildPidTab());
        _tabs.AddChild(BuildBuildCameraTab());
        _tabs.AddChild(BuildSimOptionsTab());
    }

    private Control BuildWorkbenchTab()
    {
        var scroll = CreateTabScroll("WORKBENCH", out VBoxContainer col, separation: 4, marginV: 3);

        // Live Engineering Telemetry Strip (5 KPI cells)
        var telemetryRow = new HBoxContainer();
        telemetryRow.AddThemeConstantOverride("separation", 6);
        col.AddChild(telemetryRow);

        telemetryRow.AddChild(CreateWorkbenchMetricCell("AUW MASS (g)", out _wbAuwSpec));
        telemetryRow.AddChild(CreateWorkbenchMetricCell("TWR (x:1)", out _wbTwrSpec));
        telemetryRow.AddChild(CreateWorkbenchMetricCell("HOVER THR (%)", out _wbHoverSpec));
        telemetryRow.AddChild(CreateWorkbenchMetricCell("EST. FLIGHT (min)", out _wbFlightMinSpec));
        telemetryRow.AddChild(CreateWorkbenchMetricCell("MOTOR KV / PROP", out _wbKvPropSpec));

        // Live Compatibility Warning Banner (Motorsport Amber #f5a623)
        _wbWarningBanner = new PanelContainer { Visible = false };
        _wbWarningBanner.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateAccentLeftBox(new Color(0.18f, 0.13f, 0.03f, 1f), WorkbenchAmber, 12, 7));

        var warnCol = new VBoxContainer();
        warnCol.AddThemeConstantOverride("separation", 2);
        _wbWarningBanner.AddChild(warnCol);
        warnCol.AddChild(BmwMotorsportStyle.CreateHeadingLabel("HARDWARE COMPATIBILITY WARNING", 11, WorkbenchAmber));
        _wbWarningLabel = BmwMotorsportStyle.CreateSubtleLabel(string.Empty, 12, WorkbenchAmber);
        _wbWarningLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        warnCol.AddChild(_wbWarningLabel);
        col.AddChild(_wbWarningBanner);

        // 1. FRAME
        col.AddChild(CreateComponentRow(
            "1. FRAME",
            out _wbFrameSpecLabel,
            DroneComponentCatalog.Frames,
            spec => spec.Id,
            GetFrameButtonLabel,
            _wbFrameButtons,
            id => ApplyWorkbenchSpecChange(_workingBuildSpec with { FrameId = id }, applyCameraDefaults: false)));

        // 2. FC + ESC STACK
        col.AddChild(CreateComponentRow(
            "2. FC + ESC STACK",
            out _wbStackSpecLabel,
            DroneComponentCatalog.Stacks,
            spec => spec.Id,
            GetStackButtonLabel,
            _wbStackButtons,
            id => ApplyWorkbenchSpecChange(_workingBuildSpec with { StackId = id }, applyCameraDefaults: false)));

        // 3. BRUSHLESS MOTORS
        col.AddChild(CreateComponentRow(
            "3. BRUSHLESS MOTORS",
            out _wbMotorSpecLabel,
            DroneComponentCatalog.Motors,
            spec => spec.Id,
            GetMotorButtonLabel,
            _wbMotorButtons,
            id => ApplyWorkbenchSpecChange(_workingBuildSpec with { MotorId = id }, applyCameraDefaults: false)));

        // 4. PROPELLERS
        col.AddChild(CreateComponentRow(
            "4. PROPELLERS",
            out _wbPropSpecLabel,
            DroneComponentCatalog.Propellers,
            spec => spec.Id,
            GetPropButtonLabel,
            _wbPropButtons,
            id => ApplyWorkbenchSpecChange(_workingBuildSpec with { PropId = id }, applyCameraDefaults: false)));

        // 5. LIPO / LI-ION BATTERY
        col.AddChild(CreateComponentRow(
            "5. LIPO / LI-ION BATTERY",
            out _wbBatterySpecLabel,
            DroneComponentCatalog.Batteries,
            spec => spec.Id,
            GetBatteryButtonLabel,
            _wbBatteryButtons,
            id => ApplyWorkbenchSpecChange(_workingBuildSpec with { BatteryId = id }, applyCameraDefaults: false)));

        // 6. CAMERA & VTX
        col.AddChild(CreateComponentRow(
            "6. CAMERA & VTX",
            out _wbCameraSpecLabel,
            DroneComponentCatalog.CamerasVtx,
            spec => spec.Id,
            GetCameraButtonLabel,
            _wbCameraButtons,
            id => ApplyWorkbenchSpecChange(_workingBuildSpec with { CameraVtxId = id }, applyCameraDefaults: true)));

        return scroll;
    }

    private static PanelContainer CreateWorkbenchMetricCell(string caption, out Label valueLabel)
    {
        var cell = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        cell.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderStrong, 1, 8, 3));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 1);
        cell.AddChild(vbox);

        valueLabel = BmwMotorsportStyle.CreateMonoLabel("--", 14, BmwMotorsportStyle.InkWhite);
        valueLabel.ClipText = true;
        vbox.AddChild(valueLabel);

        var cap = BmwMotorsportStyle.CreateHeadingLabel(caption, 10, BmwMotorsportStyle.MutedText);
        cap.ClipText = true;
        vbox.AddChild(cap);

        return cell;
    }

    private static PanelContainer CreateComponentRow<TSpec>(
        string categoryLabel,
        out Label specReadoutLabel,
        IReadOnlyList<TSpec> items,
        Func<TSpec, string> idSelector,
        Func<TSpec, string> labelSelector,
        List<(string Id, Button Btn)> buttonRegistry,
        Action<string> onSelect)
    {
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        card.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderStrong, 1, 8, 3));

        var rowCol = new VBoxContainer();
        rowCol.AddThemeConstantOverride("separation", 2);
        card.AddChild(rowCol);

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 10);
        rowCol.AddChild(headerRow);

        var catLbl = BmwMotorsportStyle.CreateHeadingLabel(categoryLabel, 11, BmwMotorsportStyle.InkWhite);
        headerRow.AddChild(catLbl);

        specReadoutLabel = BmwMotorsportStyle.CreateMonoLabel(string.Empty, 11, BmwMotorsportStyle.BodyText, HorizontalAlignment.Right);
        specReadoutLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        specReadoutLabel.ClipText = true;
        headerRow.AddChild(specReadoutLabel);

        var btnRow = new HBoxContainer();
        btnRow.AddThemeConstantOverride("separation", 6);
        rowCol.AddChild(btnRow);

        foreach (TSpec item in items)
        {
            string capturedId = idSelector(item);
            string displayLabel = labelSelector(item);
            Button chip = BmwMotorsportStyle.CreateSelectableChip(
                displayLabel,
                selected: false,
                () => onSelect(capturedId),
                24f);
            chip.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            chip.AddThemeFontSizeOverride("font_size", 11);
            chip.ClipText = true;
            buttonRegistry.Add((capturedId, chip));
            btnRow.AddChild(chip);
        }

        return card;
    }

    private static string GetFrameButtonLabel(DroneFrameSpec spec) => spec.Id switch
    {
        DroneComponentCatalog.FrameFreestyle5InId => "5\" Freestyle",
        DroneComponentCatalog.FrameRace5InId => "5\" Race",
        DroneComponentCatalog.FrameCinewhoop35InId => "3.5\" Cinewhoop",
        DroneComponentCatalog.FrameLongRange7InId => "7\" Long-Range",
        _ => spec.ShortName,
    };

    private static string GetStackButtonLabel(FcEscStackSpec spec) => spec.Id switch
    {
        DroneComponentCatalog.StackF755A30x30Id => "F722 55A 30×30",
        DroneComponentCatalog.StackH765ARaceId => "H743 65A Race",
        DroneComponentCatalog.StackF440A20x20Id => "F405 40A 20×20",
        _ => spec.ShortName,
    };

    private static string GetMotorButtonLabel(MotorSpec spec) => spec.ShortName;

    private static string GetPropButtonLabel(PropellerSpec spec) => spec.Id switch
    {
        DroneComponentCatalog.Prop51433BId => "5.1×4.3×3",
        DroneComponentCatalog.Prop51493BRaceId => "5.1×4.9×3 Race",
        DroneComponentCatalog.Prop35255BCineId => "3.5×2.5×5 Cine",
        DroneComponentCatalog.Prop70403BLrId => "7.0×4.0×3 LR",
        _ => spec.ShortName,
    };

    private static string GetBatteryButtonLabel(BatterySpec spec) => spec.Id switch
    {
        DroneComponentCatalog.Battery6S1300Id => "6S 1300mAh",
        DroneComponentCatalog.Battery6S1100Id => "6S 1100mAh",
        DroneComponentCatalog.Battery4S850Id => "4S 850mAh",
        DroneComponentCatalog.Battery6S2600LiIonId => "6S 2600mAh LR",
        _ => spec.ShortName,
    };

    private static string GetCameraButtonLabel(CameraVtxSpec spec) => spec.Id switch
    {
        DroneComponentCatalog.CamAnalog1200TvlId => "Analog 1200TVL",
        DroneComponentCatalog.CamRaceMicroId => "Race Micro Stubby",
        DroneComponentCatalog.CamHdActionId => "Digital HD + Action",
        _ => spec.ShortName,
    };

    private Control BuildRatesTab()
    {
        var scroll = CreateTabScroll("RATES", out VBoxContainer col);

        // Quick Handling Presets Bar
        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("QUICK HANDLING PRESETS"));

        var presetBarRow = new HBoxContainer();
        presetBarRow.AddThemeConstantOverride("separation", 6);
        col.AddChild(presetBarRow);

        foreach (FlightHandlingPreset handling in FlightHandlingPresetCatalog.GetAll())
        {
            FlightHandlingPreset captured = handling;
            string btnLabel = handling.Id switch
            {
                FlightHandlingPresetCatalog.CinematicSmoothId => "Cinematic",
                FlightHandlingPresetCatalog.BeginnerTrainerId => "Beginner",
                _ => handling.Name,
            };
            Button presetBtn = BmwMotorsportStyle.CreateSelectableChip(
                btnLabel,
                selected: false,
                () => ApplyHandlingPreset(captured),
                32f);
            presetBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            presetBtn.AddThemeFontSizeOverride("font_size", 11);
            _handlingPresetButtons.Add((handling, presetBtn));
            presetBarRow.AddChild(presetBtn);
        }

        _handlingPresetDescLabel = BmwMotorsportStyle.CreateSubtleLabel(
            "Select a quick handling preset to apply tuned Actual rates, throttle curve, Airmode, and max angle.",
            11,
            BmwMotorsportStyle.MutedText);
        _handlingPresetDescLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(_handlingPresetDescLabel);

        // Active Flight Mode + Airmode Row
        var flightModeRow = new HBoxContainer();
        flightModeRow.AddThemeConstantOverride("separation", 6);
        col.AddChild(flightModeRow);

        var fmLbl = BmwMotorsportStyle.CreateHeadingLabel("FLIGHT MODE", 12, BmwMotorsportStyle.BodyText);
        fmLbl.CustomMinimumSize = new Vector2(110f, 0f);
        flightModeRow.AddChild(fmLbl);

        foreach ((FlightMode mode, string tag) in FlightModeChips)
        {
            FlightMode capturedMode = mode;
            Button modeBtn = BmwMotorsportStyle.CreateSelectableChip(
                tag,
                mode == _activeFlightMode,
                () =>
                {
                    _activeFlightMode = capturedMode;
                    SyncFlightModeButtons();
                    FlightModeSelected?.Invoke(capturedMode);
                },
                34f);
            modeBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            modeBtn.AddThemeFontSizeOverride("font_size", 12);
            _flightModeButtons.Add((mode, modeBtn));
            flightModeRow.AddChild(modeBtn);
        }

        _airmodeToggle = new CheckButton
        {
            Text = "AIRMODE: ON",
            ButtonPressed = true,
            CustomMinimumSize = new Vector2(146f, 34f),
        };
        _airmodeToggle.AddThemeFontSizeOverride("font_size", 12);
        _airmodeToggle.Toggled += pressed =>
        {
            _airmodeToggle.Text = pressed ? "AIRMODE: ON" : "AIRMODE: OFF";
            if (_suppressUiEvents)
            {
                return;
            }

            MutatePreset(p => p with { AirmodeEnabled = pressed });
        };
        flightModeRow.AddChild(_airmodeToggle);

        // Throttle Curve Sliders
        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("THROTTLE CURVE"));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider(
            "Throttle Mid",
            15f,
            70f,
            1f,
            "0",
            v => MutatePreset(p => p with { ThrottleMid = v * 0.01f }),
            out _throttleMidSlider,
            out _throttleMidValueLabel,
            valueSuffix: "%"));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider(
            "Throttle Expo",
            0f,
            85f,
            1f,
            "0",
            v => MutatePreset(p => p with { ThrottleExpo = v * 0.01f }),
            out _throttleExpoSlider,
            out _throttleExpoValueLabel,
            valueSuffix: "%"));

        var modeRow = new HBoxContainer();
        modeRow.AddThemeConstantOverride("separation", 8);
        col.AddChild(modeRow);

        var modeLbl = BmwMotorsportStyle.CreateHeadingLabel("RATE MODEL", 13, BmwMotorsportStyle.BodyText);
        modeLbl.CustomMinimumSize = new Vector2(126f, 0f);
        modeRow.AddChild(modeLbl);

        _actualRateChip = BmwMotorsportStyle.CreateSelectableChip("ACTUAL RATES", true, () => SetRateType(RateType.Actual), 38f);
        _bfRateChip = BmwMotorsportStyle.CreateSelectableChip("BETAFLIGHT RATES", false, () => SetRateType(RateType.Betaflight), 38f);
        modeRow.AddChild(_actualRateChip);
        modeRow.AddChild(_bfRateChip);

        // ACTUAL RATES BOX
        _actualRatesBox = new VBoxContainer();
        _actualRatesBox.AddThemeConstantOverride("separation", 6);
        col.AddChild(_actualRatesBox);

        _actualRatesBox.AddChild(BmwMotorsportStyle.CreateSectionHeader("ROLL AXIS (ACTUAL)"));
        _actualRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Center Sensitivity (°/s)", 20f, 500f, 5f, "0",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { ActualRoll = p.RateProfile.ActualRoll with { CenterSensitivityDegPerSec = v } } }),
            out _actRollCenter, out _));
        _actualRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Max Rate (°/s)", 200f, 1400f, 10f, "0",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { ActualRoll = p.RateProfile.ActualRoll with { MaxRateDegPerSec = v } } }),
            out _actRollMax, out _));
        _actualRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Expo", 0f, 0.95f, 0.01f, "0.00",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { ActualRoll = p.RateProfile.ActualRoll with { Expo = v } } }),
            out _actRollExpo, out _));

        _actualRatesBox.AddChild(BmwMotorsportStyle.CreateSectionHeader("PITCH AXIS (ACTUAL)"));
        _actualRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Center Sensitivity (°/s)", 20f, 500f, 5f, "0",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { ActualPitch = p.RateProfile.ActualPitch with { CenterSensitivityDegPerSec = v } } }),
            out _actPitchCenter, out _));
        _actualRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Max Rate (°/s)", 200f, 1400f, 10f, "0",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { ActualPitch = p.RateProfile.ActualPitch with { MaxRateDegPerSec = v } } }),
            out _actPitchMax, out _));
        _actualRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Expo", 0f, 0.95f, 0.01f, "0.00",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { ActualPitch = p.RateProfile.ActualPitch with { Expo = v } } }),
            out _actPitchExpo, out _));

        _actualRatesBox.AddChild(BmwMotorsportStyle.CreateSectionHeader("YAW AXIS (ACTUAL)"));
        _actualRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Center Sensitivity (°/s)", 20f, 500f, 5f, "0",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { ActualYaw = p.RateProfile.ActualYaw with { CenterSensitivityDegPerSec = v } } }),
            out _actYawCenter, out _));
        _actualRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Max Rate (°/s)", 200f, 1400f, 10f, "0",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { ActualYaw = p.RateProfile.ActualYaw with { MaxRateDegPerSec = v } } }),
            out _actYawMax, out _));
        _actualRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Expo", 0f, 0.95f, 0.01f, "0.00",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { ActualYaw = p.RateProfile.ActualYaw with { Expo = v } } }),
            out _actYawExpo, out _));

        // BETAFLIGHT RATES BOX
        _bfRatesBox = new VBoxContainer { Visible = false };
        _bfRatesBox.AddThemeConstantOverride("separation", 6);
        col.AddChild(_bfRatesBox);

        _bfRatesBox.AddChild(BmwMotorsportStyle.CreateSectionHeader("ROLL AXIS (BETAFLIGHT)"));
        _bfRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("RC Rate", 0.50f, 2.50f, 0.05f, "0.00",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { BetaflightRoll = p.RateProfile.BetaflightRoll with { RcRate = v } } }),
            out _bfRollRc, out _));
        _bfRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Super Rate", 0.00f, 0.95f, 0.01f, "0.00",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { BetaflightRoll = p.RateProfile.BetaflightRoll with { SuperRate = v } } }),
            out _bfRollSuper, out _));
        _bfRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("RC Expo", 0.00f, 0.95f, 0.01f, "0.00",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { BetaflightRoll = p.RateProfile.BetaflightRoll with { RcExpo = v } } }),
            out _bfRollExpo, out _));

        _bfRatesBox.AddChild(BmwMotorsportStyle.CreateSectionHeader("PITCH AXIS (BETAFLIGHT)"));
        _bfRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("RC Rate", 0.50f, 2.50f, 0.05f, "0.00",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { BetaflightPitch = p.RateProfile.BetaflightPitch with { RcRate = v } } }),
            out _bfPitchRc, out _));
        _bfRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Super Rate", 0.00f, 0.95f, 0.01f, "0.00",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { BetaflightPitch = p.RateProfile.BetaflightPitch with { SuperRate = v } } }),
            out _bfPitchSuper, out _));
        _bfRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("RC Expo", 0.00f, 0.95f, 0.01f, "0.00",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { BetaflightPitch = p.RateProfile.BetaflightPitch with { RcExpo = v } } }),
            out _bfPitchExpo, out _));

        _bfRatesBox.AddChild(BmwMotorsportStyle.CreateSectionHeader("YAW AXIS (BETAFLIGHT)"));
        _bfRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("RC Rate", 0.50f, 2.50f, 0.05f, "0.00",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { BetaflightYaw = p.RateProfile.BetaflightYaw with { RcRate = v } } }),
            out _bfYawRc, out _));
        _bfRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Super Rate", 0.00f, 0.95f, 0.01f, "0.00",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { BetaflightYaw = p.RateProfile.BetaflightYaw with { SuperRate = v } } }),
            out _bfYawSuper, out _));
        _bfRatesBox.AddChild(BmwMotorsportStyle.CreateLabeledSlider("RC Expo", 0.00f, 0.95f, 0.01f, "0.00",
            v => MutatePreset(p => p with { RateProfile = p.RateProfile with { BetaflightYaw = p.RateProfile.BetaflightYaw with { RcExpo = v } } }),
            out _bfYawExpo, out _));

        return scroll;
    }

    private Control BuildPidTab()
    {
        var scroll = CreateTabScroll("PID", out VBoxContainer col);

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("ROLL PID GAINS"));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Roll P", 0.020f, 0.250f, 0.005f, "0.000",
            v => MutatePidPreset(p => p with { PidGains = p.PidGains with { Roll = p.PidGains.Roll with { P = v } } }),
            out _pidRollP, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Roll I", 0.020f, 0.400f, 0.010f, "0.000",
            v => MutatePidPreset(p => p with { PidGains = p.PidGains with { Roll = p.PidGains.Roll with { I = v } } }),
            out _pidRollI, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Roll D", 0.0002f, 0.0080f, 0.0002f, "0.0000",
            v => MutatePidPreset(p => p with { PidGains = p.PidGains with { Roll = p.PidGains.Roll with { D = v } } }),
            out _pidRollD, out _));

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("PITCH PID GAINS"));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Pitch P", 0.020f, 0.250f, 0.005f, "0.000",
            v => MutatePidPreset(p => p with { PidGains = p.PidGains with { Pitch = p.PidGains.Pitch with { P = v } } }),
            out _pidPitchP, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Pitch I", 0.020f, 0.400f, 0.010f, "0.000",
            v => MutatePidPreset(p => p with { PidGains = p.PidGains with { Pitch = p.PidGains.Pitch with { I = v } } }),
            out _pidPitchI, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Pitch D", 0.0002f, 0.0080f, 0.0002f, "0.0000",
            v => MutatePidPreset(p => p with { PidGains = p.PidGains with { Pitch = p.PidGains.Pitch with { D = v } } }),
            out _pidPitchD, out _));

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("YAW PID GAINS"));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Yaw P", 0.020f, 0.280f, 0.005f, "0.000",
            v => MutatePidPreset(p => p with { PidGains = p.PidGains with { Yaw = p.PidGains.Yaw with { P = v } } }),
            out _pidYawP, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Yaw I", 0.020f, 0.400f, 0.010f, "0.000",
            v => MutatePidPreset(p => p with { PidGains = p.PidGains with { Yaw = p.PidGains.Yaw with { I = v } } }),
            out _pidYawI, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Yaw D", 0.0000f, 0.0040f, 0.0002f, "0.0000",
            v => MutatePidPreset(p => p with { PidGains = p.PidGains with { Yaw = p.PidGains.Yaw with { D = v } } }),
            out _pidYawD, out _));

        return scroll;
    }

    private Control BuildBuildCameraTab()
    {
        var scroll = CreateTabScroll("BUILD & CAMERA", out VBoxContainer col);

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("AIRFRAME PHYSICS SCALING"));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Weight Scale (x)", 0.70f, 1.40f, 0.02f, "0.00",
            v => MutatePreset(p => p with { WeightScale = v }),
            out _weightScaleSlider, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Thrust Scale (x)", 0.70f, 1.40f, 0.02f, "0.00",
            v => MutatePreset(p => p with { ThrustScale = v }),
            out _thrustScaleSlider, out _));

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("FPV CAMERA ERGONOMICS (RANKED SAFE)"));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Camera Uptilt (°)", 0f, 60f, 1f, "0",
            v => MutatePreset(p => p with { CameraUptiltDeg = v }),
            out _camTiltSlider, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Camera FOV (°)", 85f, 140f, 1f, "0",
            v => MutatePreset(p => p with { CameraFovDeg = v }),
            out _camFovSlider, out _));

        var infoLbl = BmwMotorsportStyle.CreateSubtleLabel(
            "Changing Rates, PIDs, or Camera Uptilt/FOV keeps Stock presets RANKED for Time Trial leaderboards. Modifying Weight or Thrust Scale marks runs UNRANKED.",
            13,
            BmwMotorsportStyle.BodyText);
        infoLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(infoLbl);

        return scroll;
    }

    private Control BuildSimOptionsTab()
    {
        var scroll = CreateTabScroll("SIM OPTIONS", out VBoxContainer col);

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("FLIGHT SIMULATION REALISM"));

        _damageToggle = new CheckButton
        {
            Text = "REALISTIC CRASH DAMAGE (BENT PROPS & BROKEN MOTORS)",
        };
        _damageToggle.Toggled += pressed =>
        {
            if (_suppressUiEvents)
            {
                return;
            }

            _simOptions = _simOptions with { DamageEnabled = pressed };
            SimOptionsChanged?.Invoke(_simOptions);
        };
        col.AddChild(_damageToggle);

        _infiniteBatteryToggle = new CheckButton
        {
            Text = "INFINITE BATTERY (STILL SIMULATES REALISTIC LIPO VOLTAGE SAG)",
            ButtonPressed = true,
        };
        _infiniteBatteryToggle.Toggled += pressed =>
        {
            if (_suppressUiEvents)
            {
                return;
            }

            _simOptions = _simOptions with { InfiniteBattery = pressed };
            SimOptionsChanged?.Invoke(_simOptions);
        };
        col.AddChild(_infiniteBatteryToggle);

        _manualArmToggle = new CheckButton
        {
            Text = "REQUIRE MANUAL ARM (BETAFLIGHT PRE-ARM SAFETY & THROTTLE CHECK)",
        };
        _manualArmToggle.Toggled += pressed =>
        {
            if (_suppressUiEvents)
            {
                return;
            }

            _simOptions = _simOptions with { RequireManualArm = pressed };
            SimOptionsChanged?.Invoke(_simOptions);
        };
        col.AddChild(_manualArmToggle);

        return scroll;
    }

    private static ScrollContainer CreateTabScroll(string tabName, out VBoxContainer content, int separation = 11, int marginV = 10)
    {
        var scroll = new ScrollContainer
        {
            Name = tabName,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };

        var margin = new MarginContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        margin.AddThemeConstantOverride("margin_left", 10);
        margin.AddThemeConstantOverride("margin_right", 14);
        margin.AddThemeConstantOverride("margin_top", marginV);
        margin.AddThemeConstantOverride("margin_bottom", marginV);
        scroll.AddChild(margin);

        content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        content.AddThemeConstantOverride("separation", separation);
        margin.AddChild(content);

        return scroll;
    }
}
