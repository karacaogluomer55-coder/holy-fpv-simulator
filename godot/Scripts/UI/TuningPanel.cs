using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;
using HolyFpv.Core.Physics;
using HolyFpv.Core.Presets;

namespace HolyFpv.Godot.UI;

public readonly record struct SimGameplayOptions(
    bool DamageEnabled,
    bool InfiniteBattery,
    bool RequireManualArm);

/// <summary>
/// Garage &amp; Betaflight Tuning modal overlay with Stock + Custom preset management,
/// Actual/Betaflight Rates, 3-axis PID sliders, Build &amp; Camera settings (with Unranked indicator),
/// and Simulation options. Applies immediately on close.
/// </summary>
public partial class TuningPanel : Control
{
    public event Action<QuadParameters>? PresetApplied;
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
        SyncControlsFromWorkingPreset();
        SyncSimOptionControls();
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
            _presetListContainer.AddChild(btn);
        }
    }

    private void SelectPreset(QuadParameters preset)
    {
        _workingPreset = preset;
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
        UpdateSpecHeaderAndRankedBanner();
        _suppressUiEvents = false;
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

        AddChild(BmwMotorsportStyle.CreateScrimOverlay());

        var outerMargin = new MarginContainer();
        BmwMotorsportStyle.SetFullRect(outerMargin);
        outerMargin.AddThemeConstantOverride("margin_left", 48);
        outerMargin.AddThemeConstantOverride("margin_right", 48);
        outerMargin.AddThemeConstantOverride("margin_top", 28);
        outerMargin.AddThemeConstantOverride("margin_bottom", 28);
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
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCard, BmwMotorsportStyle.BorderHairline, 1, 24, 20));
        frameCol.AddChild(mainCard);

        var cardCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        cardCol.AddThemeConstantOverride("separation", 14);
        mainCard.AddChild(cardCol);

        // Top Bar
        var topRow = new HBoxContainer();
        cardCol.AddChild(topRow);

        var titleCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titleCol.AddThemeConstantOverride("separation", 3);
        topRow.AddChild(titleCol);
        titleCol.AddChild(BmwMotorsportStyle.CreateHeadingLabel("GARAGE & BETAFLIGHT TUNING", 24, BmwMotorsportStyle.InkWhite));
        _selectedTitleLabel = BmwMotorsportStyle.CreateHeadingLabel("5\" FREESTYLE 6S", 13, BmwMotorsportStyle.MBlueDark);
        titleCol.AddChild(_selectedTitleLabel);

        var closeTopBtn = BmwMotorsportStyle.CreatePrimaryButton("APPLY & CLOSE", ApplyAndClose, 42f);
        closeTopBtn.CustomMinimumSize = new Vector2(180f, 42f);
        closeTopBtn.Alignment = HorizontalAlignment.Center;
        topRow.AddChild(closeTopBtn);

        cardCol.AddChild(new HSeparator());

        // Split Body: Left Preset Sidebar | Right Tabs
        var bodySplit = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        bodySplit.AddThemeConstantOverride("separation", 16);
        cardCol.AddChild(bodySplit);

        // LEFT SIDEBAR
        var sidebarPanel = new PanelContainer
        {
            CustomMinimumSize = new Vector2(280f, 0f),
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
        rightCol.AddThemeConstantOverride("separation", 10);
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

        // Tabs
        var tabs = new TabContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        rightCol.AddChild(tabs);

        tabs.AddChild(BuildRatesTab());
        tabs.AddChild(BuildPidTab());
        tabs.AddChild(BuildBuildCameraTab());
        tabs.AddChild(BuildSimOptionsTab());
    }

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
            v => MutatePreset(p => p with { PidGains = p.PidGains with { Roll = p.PidGains.Roll with { P = v } } }),
            out _pidRollP, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Roll I", 0.020f, 0.400f, 0.010f, "0.000",
            v => MutatePreset(p => p with { PidGains = p.PidGains with { Roll = p.PidGains.Roll with { I = v } } }),
            out _pidRollI, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Roll D", 0.0002f, 0.0080f, 0.0002f, "0.0000",
            v => MutatePreset(p => p with { PidGains = p.PidGains with { Roll = p.PidGains.Roll with { D = v } } }),
            out _pidRollD, out _));

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("PITCH PID GAINS"));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Pitch P", 0.020f, 0.250f, 0.005f, "0.000",
            v => MutatePreset(p => p with { PidGains = p.PidGains with { Pitch = p.PidGains.Pitch with { P = v } } }),
            out _pidPitchP, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Pitch I", 0.020f, 0.400f, 0.010f, "0.000",
            v => MutatePreset(p => p with { PidGains = p.PidGains with { Pitch = p.PidGains.Pitch with { I = v } } }),
            out _pidPitchI, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Pitch D", 0.0002f, 0.0080f, 0.0002f, "0.0000",
            v => MutatePreset(p => p with { PidGains = p.PidGains with { Pitch = p.PidGains.Pitch with { D = v } } }),
            out _pidPitchD, out _));

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("YAW PID GAINS"));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Yaw P", 0.020f, 0.280f, 0.005f, "0.000",
            v => MutatePreset(p => p with { PidGains = p.PidGains with { Yaw = p.PidGains.Yaw with { P = v } } }),
            out _pidYawP, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Yaw I", 0.020f, 0.400f, 0.010f, "0.000",
            v => MutatePreset(p => p with { PidGains = p.PidGains with { Yaw = p.PidGains.Yaw with { I = v } } }),
            out _pidYawI, out _));
        col.AddChild(BmwMotorsportStyle.CreateLabeledSlider("Yaw D", 0.0000f, 0.0040f, 0.0002f, "0.0000",
            v => MutatePreset(p => p with { PidGains = p.PidGains with { Yaw = p.PidGains.Yaw with { D = v } } }),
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

    private static ScrollContainer CreateTabScroll(string tabName, out VBoxContainer content)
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
        margin.AddThemeConstantOverride("margin_top", 10);
        margin.AddThemeConstantOverride("margin_bottom", 10);
        scroll.AddChild(margin);

        content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        content.AddThemeConstantOverride("separation", 11);
        margin.AddChild(content);

        return scroll;
    }
}
