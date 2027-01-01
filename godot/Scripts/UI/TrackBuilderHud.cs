using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using HolyFpv.Core.Builder;
using HolyFpv.Godot.Builder;

namespace HolyFpv.Godot.UI;

/// <summary>
/// BMW M dark motorsport Stadium Track &amp; Texture Builder HUD overlay on MenuLayer.
/// Crisp 0px corners, tricolor stripe, zero overlapping text at 1280x720, and click-through center 3D viewport.
/// </summary>
public partial class TrackBuilderHud : Control
{
    public event Action? TestFlyRequested;
    public event Action? RaceTrackRequested;
    public event Action? ExitToMenuRequested;

    private static readonly TrackObjectType[] GatePaletteOrder =
    [
        TrackObjectType.StartFinishArch,
        TrackObjectType.RaceGate,
        TrackObjectType.DiveGate,
        TrackObjectType.NeonRing,
        TrackObjectType.SlalomFlag,
    ];

    private static readonly TrackObjectType[] ObstaclePaletteOrder =
    [
        TrackObjectType.ConcreteBlock,
        TrackObjectType.ShippingContainer,
        TrackObjectType.PipeTunnel,
        TrackObjectType.FreestyleRamp,
        TrackObjectType.ScaffoldingTower,
        TrackObjectType.TireBarrier,
        TrackObjectType.FloodlightPole,
    ];

    private static readonly GroundTextureId[] GroundPresets =
    [
        GroundTextureId.StadiumTurf,
        GroundTextureId.WetAsphalt,
        GroundTextureId.IndustrialConcrete,
        GroundTextureId.DirtTrack,
        GroundTextureId.DarkNeonGrid,
    ];

    private static readonly TrackMaterialId[] MaterialPresets =
    [
        TrackMaterialId.Default,
        TrackMaterialId.WeatheredConcrete,
        TrackMaterialId.RustedSteel,
        TrackMaterialId.CarbonFiber,
        TrackMaterialId.WoodCrate,
        TrackMaterialId.MirrorMetal,
        TrackMaterialId.NeonCyan,
        TrackMaterialId.NeonOrange,
        TrackMaterialId.NeonRed,
    ];

    private readonly Dictionary<TrackObjectType, Button> _objectButtons = new();
    private readonly Dictionary<GroundTextureId, Button> _groundButtons = new();
    private readonly Dictionary<TrackMaterialId, Button> _materialButtons = new();
    private readonly List<string> _savedTrackIds = new();

    private TrackBuilderController? _controller;
    private LineEdit? _trackNameInput;
    private OptionButton? _loadTrackDropdown;
    private Button? _undoBtn;
    private Button? _redoBtn;
    private Label? _gateCountLabel;
    private Label? _selectedInfoLabel;
    private PanelContainer? _toastBanner;
    private Label? _toastLabel;
    private float _toastTimerSec;
    private bool _built;

    public string CurrentToastText => _toastLabel?.Text ?? string.Empty;

    public override void _Ready()
    {
        EnsureBuilt();
    }

    public override void _Process(double delta)
    {
        if (_toastTimerSec > 0f)
        {
            _toastTimerSec = MathF.Max(0f, _toastTimerSec - (float)delta);
            if (_toastTimerSec <= 0f && _toastBanner is not null)
            {
                _toastBanner.Visible = false;
            }
        }
    }

    public void BindController(TrackBuilderController controller)
    {
        ArgumentNullException.ThrowIfNull(controller);
        EnsureBuilt();

        if (_controller is not null)
        {
            _controller.TrackStateChanged -= RefreshFromController;
            _controller.StatusMessageRaised -= HandleStatusMessage;
        }

        _controller = controller;
        _controller.TrackStateChanged += RefreshFromController;
        _controller.StatusMessageRaised += HandleStatusMessage;
        RefreshFromController();
    }

    public void ShowStatusToast(string message, bool isError = false, float durationSec = 3.2f)
    {
        EnsureBuilt();
        if (_toastBanner is null || _toastLabel is null)
        {
            return;
        }

        _toastLabel.Text = message.ToUpperInvariant();
        _toastLabel.AddThemeColorOverride(
            "font_color",
            isError ? BmwMotorsportStyle.SemanticWarning : BmwMotorsportStyle.InkWhite);
        _toastBanner.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateAccentLeftBox(
                BmwMotorsportStyle.SurfaceCardAlpha,
                isError ? BmwMotorsportStyle.SemanticDanger : BmwMotorsportStyle.MBlueDark,
                16,
                8));
        _toastBanner.Visible = !string.IsNullOrWhiteSpace(message);
        _toastTimerSec = durationSec;
    }

    public void RefreshFromController()
    {
        EnsureBuilt();
        if (_controller is null)
        {
            return;
        }

        if (_trackNameInput is not null && !_trackNameInput.HasFocus())
        {
            _trackNameInput.Text = _controller.CurrentTrack.Name;
        }

        foreach (KeyValuePair<TrackObjectType, Button> kv in _objectButtons)
        {
            BmwMotorsportStyle.ApplyChipSelectedStyle(kv.Value, kv.Key == _controller.SelectedObjectType);
        }

        foreach (KeyValuePair<GroundTextureId, Button> kv in _groundButtons)
        {
            BmwMotorsportStyle.ApplyChipSelectedStyle(kv.Value, kv.Key == _controller.CurrentTrack.GroundTexture);
        }

        foreach (KeyValuePair<TrackMaterialId, Button> kv in _materialButtons)
        {
            BmwMotorsportStyle.ApplyChipSelectedStyle(kv.Value, kv.Key == _controller.ActiveMaterial);
        }

        if (_undoBtn is not null) _undoBtn.Disabled = !_controller.CanUndo;
        if (_redoBtn is not null) _redoBtn.Disabled = !_controller.CanRedo;

        int gates = _controller.PlacedGateCount;
        if (_gateCountLabel is not null)
        {
            _gateCountLabel.Text = $"GATES PLACED: {gates} / 2 MIN TO RACE";
            _gateCountLabel.AddThemeColorOverride(
                "font_color",
                gates >= 2 ? BmwMotorsportStyle.SemanticSuccess : BmwMotorsportStyle.SemanticWarning);
        }

        if (_selectedInfoLabel is not null)
        {
            string? selId = _controller.SelectedInstanceId;
            PlacedTrackObject? selObj = null;
            if (!string.IsNullOrEmpty(selId))
            {
                foreach (PlacedTrackObject obj in _controller.CurrentTrack.Objects)
                {
                    if (string.Equals(obj.InstanceId, selId, StringComparison.Ordinal))
                    {
                        selObj = obj;
                        break;
                    }
                }
            }

            _selectedInfoLabel.Text = selObj is not null
                ? string.Create(
                    CultureInfo.InvariantCulture,
                    $"SELECTED: {TrackBuilderController.GetObjectDisplayName(selObj.Type)}\nY={selObj.Position.Y:0.0}M  YAW={selObj.YawDeg:0}°  SCALE={selObj.Scale:0.0}X")
                : string.Create(
                    CultureInfo.InvariantCulture,
                    $"NEXT: {TrackBuilderController.GetObjectDisplayName(_controller.SelectedObjectType)}\nOFFSET=+{_controller.PlacementElevationOffsetM:0.0}M  YAW={_controller.PlacementYawDeg:0}°  SCALE={_controller.PlacementScale:0.0}X");
        }

        RefreshSavedTrackDropdown();
    }

    private void RefreshSavedTrackDropdown()
    {
        if (_loadTrackDropdown is null || _controller is null)
        {
            return;
        }

        _loadTrackDropdown.Clear();
        _savedTrackIds.Clear();
        _loadTrackDropdown.AddItem("LOAD TRACK...");

        IReadOnlyList<CustomTrackDefinition> saved = _controller.ListSavedTracks();
        foreach (CustomTrackDefinition item in saved)
        {
            _savedTrackIds.Add(item.TrackId);
            _loadTrackDropdown.AddItem(item.Name.ToUpperInvariant());
        }

        _loadTrackDropdown.Selected = 0;
    }

    private void HandleStatusMessage(string message, bool isError)
    {
        ShowStatusToast(message, isError, isError ? 4.2f : 2.6f);
    }

    private void EnsureBuilt()
    {
        if (_built)
        {
            return;
        }

        _built = true;
        Name = "TrackBuilderHud";
        ProcessMode = ProcessModeEnum.Always;
        MouseFilter = MouseFilterEnum.Ignore;
        BmwMotorsportStyle.SetFullRect(this);
        Theme = BmwMotorsportStyle.GetTheme();

        BuildTopBar();
        BuildToastBanner();
        BuildLeftDock();
        BuildRightDock();
        BuildBottomHotkeyBar();
    }

    private void BuildTopBar()
    {
        var topWrapper = new VBoxContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 0f,
            OffsetLeft = 0f,
            OffsetTop = 0f,
            OffsetRight = 0f,
            OffsetBottom = 54f,
            MouseFilter = MouseFilterEnum.Stop,
        };
        topWrapper.AddThemeConstantOverride("separation", 0);
        AddChild(topWrapper);

        topWrapper.AddChild(BmwMotorsportStyle.CreateTricolorStripe(3f));

        var barPanel = new PanelContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        barPanel.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceCardAlpha, BmwMotorsportStyle.BorderHairline, 1, 10, 6));
        topWrapper.AddChild(barPanel);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        barPanel.AddChild(row);

        var title = BmwMotorsportStyle.CreateHeadingLabel("TRACK BUILDER", 14, BmwMotorsportStyle.InkWhite);
        title.CustomMinimumSize = new Vector2(124f, 0f);
        row.AddChild(title);

        _trackNameInput = new LineEdit
        {
            PlaceholderText = "TRACK NAME",
            Text = "Stadium Canvas",
            CustomMinimumSize = new Vector2(150f, 32f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _trackNameInput.TextSubmitted += text =>
        {
            _controller?.SetTrackName(text);
            _trackNameInput.ReleaseFocus();
        };
        row.AddChild(_trackNameInput);

        row.AddChild(CreateCompactButton("SAVE", () =>
        {
            if (_controller is not null)
            {
                _controller.SaveTrack(_trackNameInput?.Text);
            }
        }, 58f));

        _loadTrackDropdown = new OptionButton
        {
            CustomMinimumSize = new Vector2(128f, 32f),
            FitToLongestItem = false,
            ClipText = true,
        };
        _loadTrackDropdown.AddThemeStyleboxOverride("normal", BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderHairline, 1, 8, 4));
        _loadTrackDropdown.ItemSelected += idx =>
        {
            int listIdx = (int)idx - 1;
            if (listIdx >= 0 && listIdx < _savedTrackIds.Count)
            {
                _controller?.LoadTrack(_savedTrackIds[listIdx]);
            }
        };
        row.AddChild(_loadTrackDropdown);

        row.AddChild(CreateCompactButton("SAMPLE 8-GATE", () => _controller?.LoadSampleCourse(), 112f));
        row.AddChild(CreateCompactButton("CLEAR", () => _controller?.ClearTrack(), 58f));

        _undoBtn = CreateCompactButton("UNDO", () => _controller?.Undo(), 56f);
        _redoBtn = CreateCompactButton("REDO", () => _controller?.Redo(), 56f);
        row.AddChild(_undoBtn);
        row.AddChild(_redoBtn);

        var testFlyBtn = BmwMotorsportStyle.CreatePrimaryButton("TEST FLY", () => TestFlyRequested?.Invoke(), 32f);
        testFlyBtn.CustomMinimumSize = new Vector2(92f, 32f);
        testFlyBtn.Alignment = HorizontalAlignment.Center;
        row.AddChild(testFlyBtn);

        var raceBtn = BmwMotorsportStyle.CreatePrimaryButton("RACE TRACK", () => RaceTrackRequested?.Invoke(), 32f);
        raceBtn.CustomMinimumSize = new Vector2(108f, 32f);
        raceBtn.Alignment = HorizontalAlignment.Center;
        raceBtn.AddThemeStyleboxOverride("normal", BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceElevated, BmwMotorsportStyle.MBlueDark, 10, 6));
        row.AddChild(raceBtn);

        var exitBtn = BmwMotorsportStyle.CreateDangerButton("MENU", () => ExitToMenuRequested?.Invoke(), 32f);
        exitBtn.CustomMinimumSize = new Vector2(64f, 32f);
        row.AddChild(exitBtn);
    }

    private void BuildToastBanner()
    {
        var anchor = new CenterContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 0f,
            OffsetLeft = 260f,
            OffsetTop = 62f,
            OffsetRight = -260f,
            OffsetBottom = 104f,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(anchor);

        _toastBanner = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _toastBanner.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceCardAlpha, BmwMotorsportStyle.MBlueDark, 16, 8));
        anchor.AddChild(_toastBanner);

        _toastLabel = BmwMotorsportStyle.CreateHeadingLabel("", 13, BmwMotorsportStyle.InkWhite);
        _toastLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _toastBanner.AddChild(_toastLabel);
    }

    private void BuildLeftDock()
    {
        var leftPanel = new PanelContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 0f,
            AnchorBottom = 1f,
            OffsetLeft = 0f,
            OffsetTop = 54f,
            OffsetRight = 248f,
            OffsetBottom = -30f,
            MouseFilter = MouseFilterEnum.Stop,
        };
        leftPanel.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.MenuSideScrim, BmwMotorsportStyle.BorderHairline, 1, 10, 10));
        AddChild(leftPanel);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        leftPanel.AddChild(scroll);

        var col = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        col.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(col);

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("GATES & MARKERS"));
        foreach (TrackObjectType type in GatePaletteOrder)
        {
            TrackObjectType captured = type;
            Button btn = BmwMotorsportStyle.CreateSelectableChip(
                TrackBuilderController.GetObjectDisplayName(captured),
                selected: captured == TrackObjectType.RaceGate,
                onPressed: () => _controller?.SetSelectedObjectType(captured),
                minHeight: 30f);
            btn.Alignment = HorizontalAlignment.Left;
            col.AddChild(btn);
            _objectButtons[captured] = btn;
        }

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("OBSTACLES & STRUCTURES"));
        foreach (TrackObjectType type in ObstaclePaletteOrder)
        {
            TrackObjectType captured = type;
            Button btn = BmwMotorsportStyle.CreateSelectableChip(
                TrackBuilderController.GetObjectDisplayName(captured),
                selected: false,
                onPressed: () => _controller?.SetSelectedObjectType(captured),
                minHeight: 30f);
            btn.Alignment = HorizontalAlignment.Left;
            col.AddChild(btn);
            _objectButtons[captured] = btn;
        }

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("ARENA GROUND TEXTURE"));
        foreach (GroundTextureId ground in GroundPresets)
        {
            GroundTextureId captured = ground;
            Button chip = BmwMotorsportStyle.CreateSelectableChip(
                TrackBuilderController.GetGroundDisplayName(captured),
                selected: captured == GroundTextureId.StadiumTurf,
                onPressed: () => _controller?.SetGroundTexture(captured),
                minHeight: 28f);
            chip.Alignment = HorizontalAlignment.Left;
            col.AddChild(chip);
            _groundButtons[captured] = chip;
        }
    }

    private void BuildRightDock()
    {
        var rightPanel = new PanelContainer
        {
            AnchorLeft = 1f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetLeft = -248f,
            OffsetTop = 54f,
            OffsetRight = 0f,
            OffsetBottom = -30f,
            MouseFilter = MouseFilterEnum.Stop,
        };
        rightPanel.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.MenuSideScrim, BmwMotorsportStyle.BorderHairline, 1, 10, 10));
        AddChild(rightPanel);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        rightPanel.AddChild(scroll);

        var col = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        col.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(col);

        // Gate Counter Card
        var gateCard = new PanelContainer();
        gateCard.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderHairline, 1, 10, 8));
        col.AddChild(gateCard);

        _gateCountLabel = BmwMotorsportStyle.CreateMonoLabel("GATES PLACED: 0 / 2 MIN TO RACE", 11, BmwMotorsportStyle.SemanticWarning);
        _gateCountLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        gateCard.AddChild(_gateCountLabel);

        // Transform Controls
        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("OBJECT TRANSFORM"));

        _selectedInfoLabel = BmwMotorsportStyle.CreateMonoLabel("NEXT: RACE GATE", 10, BmwMotorsportStyle.BodyText);
        _selectedInfoLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        col.AddChild(_selectedInfoLabel);

        var rotRow = new HBoxContainer();
        rotRow.AddThemeConstantOverride("separation", 4);
        col.AddChild(rotRow);
        rotRow.AddChild(CreateExpandMiniButton("-45°", () => _controller?.RotateSelected(-45f)));
        rotRow.AddChild(CreateExpandMiniButton("+15°", () => _controller?.RotateSelected(15f)));
        rotRow.AddChild(CreateExpandMiniButton("+45°", () => _controller?.RotateSelected(45f)));

        var elevRow = new HBoxContainer();
        elevRow.AddThemeConstantOverride("separation", 4);
        col.AddChild(elevRow);
        elevRow.AddChild(CreateExpandMiniButton("HEIGHT -1M", () => _controller?.AdjustElevation(-1f)));
        elevRow.AddChild(CreateExpandMiniButton("HEIGHT +1M", () => _controller?.AdjustElevation(1f)));

        var scaleRow = new HBoxContainer();
        scaleRow.AddThemeConstantOverride("separation", 4);
        col.AddChild(scaleRow);
        scaleRow.AddChild(CreateExpandMiniButton("SCALE -", () => _controller?.AdjustScale(-0.1f)));
        scaleRow.AddChild(CreateExpandMiniButton("SCALE +", () => _controller?.AdjustScale(0.1f)));

        var deleteBtn = BmwMotorsportStyle.CreateDangerButton("DELETE SELECTED (DEL)", () => _controller?.DeleteSelected(), 30f);
        col.AddChild(deleteBtn);

        // Surface Material Painter (9 materials)
        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("SURFACE MATERIAL PAINTER"));
        foreach (TrackMaterialId mat in MaterialPresets)
        {
            TrackMaterialId captured = mat;
            Button chip = BmwMotorsportStyle.CreateSelectableChip(
                TrackBuilderController.GetMaterialDisplayName(captured),
                selected: captured == TrackMaterialId.Default,
                onPressed: () => _controller?.SetActiveMaterial(captured, applyToSelected: true),
                minHeight: 28f);
            chip.Alignment = HorizontalAlignment.Left;
            col.AddChild(chip);
            _materialButtons[captured] = chip;
        }
    }

    private void BuildBottomHotkeyBar()
    {
        var bottomPanel = new PanelContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 1f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetLeft = 0f,
            OffsetTop = -30f,
            OffsetRight = 0f,
            OffsetBottom = 0f,
            MouseFilter = MouseFilterEnum.Stop,
        };
        bottomPanel.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderHairline, 1, 14, 4));
        AddChild(bottomPanel);

        var hotkeys = BmwMotorsportStyle.CreateMonoLabel(
            "[WASD/QE] MOVE   [RMB] LOOK   [LMB] PLACE   [R] ROTATE   [PGUP/DN] HEIGHT   [+/-] SCALE   [DEL] DELETE   [CTRL+Z/Y] UNDO/REDO   [ESC] MENU",
            11,
            BmwMotorsportStyle.BodyText,
            HorizontalAlignment.Center);
        bottomPanel.AddChild(hotkeys);
    }

    private static Button CreateCompactButton(string text, Action onPressed, float minWidth)
    {
        Button btn = BmwMotorsportStyle.CreateSecondaryButton(text, onPressed, 32f);
        btn.CustomMinimumSize = new Vector2(minWidth, 32f);
        return btn;
    }

    private static Button CreateExpandMiniButton(string text, Action onPressed)
    {
        Button btn = BmwMotorsportStyle.CreateSecondaryButton(text, onPressed, 28f);
        btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return btn;
    }
}
