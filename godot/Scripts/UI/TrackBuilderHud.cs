using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using HolyFpv.Core.Builder;
using HolyFpv.Godot.Builder;

namespace HolyFpv.Godot.UI;

/// <summary>
/// Restored single-drawer BMW M Stadium Track &amp; Texture Builder HUD.
/// Slim top action bar + ONE collapsible 280px right drawer (BUILD | PAINT | GROUND),
/// giving 78–100% open 3D Stadium viewport and clean H-key toggle.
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

    private static readonly (GroundTextureId Id, string Subtitle)[] GroundPresets =
    [
        (GroundTextureId.StadiumTurf, "Floodlit stadium grass & lane turf"),
        (GroundTextureId.WetAsphalt, "Rain-slicked SSR racing tarmac"),
        (GroundTextureId.IndustrialConcrete, "Weathered concrete slab floor"),
        (GroundTextureId.DirtTrack, "Compacted rally dirt & gravel"),
        (GroundTextureId.DarkNeonGrid, "Night-ops dark luminous grid"),
    ];

    private static readonly (TrackMaterialId Id, Color Swatch)[] MaterialPresets =
    [
        (TrackMaterialId.Default, Color.FromHtml("#5a636e")),
        (TrackMaterialId.WeatheredConcrete, Color.FromHtml("#8d9092")),
        (TrackMaterialId.RustedSteel, Color.FromHtml("#8f4a2a")),
        (TrackMaterialId.CarbonFiber, Color.FromHtml("#222529")),
        (TrackMaterialId.WoodCrate, Color.FromHtml("#9d7646")),
        (TrackMaterialId.MirrorMetal, Color.FromHtml("#cfd7e2")),
        (TrackMaterialId.NeonCyan, Color.FromHtml("#00e5ff")),
        (TrackMaterialId.NeonOrange, Color.FromHtml("#ff7a00")),
        (TrackMaterialId.NeonRed, Color.FromHtml("#e22718")),
    ];

    private static readonly string[] DrawerTabNames = ["BUILD", "PAINT", "GROUND"];

    private readonly Dictionary<TrackObjectType, Button> _objectButtons = new();
    private readonly Dictionary<GroundTextureId, PanelContainer> _groundCards = new();
    private readonly Dictionary<TrackMaterialId, PanelContainer> _materialCards = new();
    private readonly List<string> _savedTrackIds = new();
    private readonly Button[] _drawerTabButtons = new Button[3];
    private readonly Control[] _drawerTabPages = new Control[3];

    private TrackBuilderController? _controller;
    private LineEdit? _trackNameInput;
    private OptionButton? _loadTrackDropdown;
    private Button? _undoBtn;
    private Button? _redoBtn;
    private Button? _toggleDrawerBtn;
    private PanelContainer? _rightDrawer;
    private Label? _gateCountLabel;
    private Label? _selectedInfoLabel;
    private Label? _paintStatusLabel;
    private CenterContainer? _toastAnchor;
    private PanelContainer? _toastBanner;
    private Label? _toastLabel;
    private float _toastTimerSec;
    private int _activeDrawerTab;
    private bool _drawerVisible = true;
    private bool _built;

    public string CurrentToastText => _toastLabel?.Text ?? string.Empty;

    public bool IsDrawerVisible => _drawerVisible;

    public int ActiveDrawerTab => _activeDrawerTab;

    public override void _Ready()
    {
        EnsureBuilt();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!Visible || !_built)
        {
            return;
        }

        if (GetViewport().GuiGetFocusOwner() is LineEdit)
        {
            return;
        }

        if (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo)
        {
            Key key = keyEvent.PhysicalKeycode != Key.None ? keyEvent.PhysicalKeycode : keyEvent.Keycode;
            if (key == Key.H)
            {
                SetDrawerVisible(!_drawerVisible);
                GetViewport().SetInputAsHandled();
            }
        }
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

    public void SelectDrawerTab(int index)
    {
        EnsureBuilt();
        _activeDrawerTab = Math.Clamp(index, 0, DrawerTabNames.Length - 1);
        for (int i = 0; i < DrawerTabNames.Length; i++)
        {
            bool active = i == _activeDrawerTab;
            BmwMotorsportStyle.ApplyChipSelectedStyle(_drawerTabButtons[i], active);
            _drawerTabPages[i].Visible = active;
        }
    }

    public void SetDrawerVisible(bool visible)
    {
        EnsureBuilt();
        _drawerVisible = visible;
        if (_rightDrawer is not null)
        {
            _rightDrawer.Visible = visible;
        }

        if (_toggleDrawerBtn is not null)
        {
            _toggleDrawerBtn.Text = visible ? "HIDE PANEL (H)" : "SHOW PANEL (H)";
        }

        if (_toastAnchor is not null)
        {
            _toastAnchor.OffsetRight = visible ? -296f : -24f;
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

        foreach (KeyValuePair<GroundTextureId, PanelContainer> kv in _groundCards)
        {
            BmwMotorsportStyle.ApplyChoiceCardStyle(kv.Value, kv.Key == _controller.CurrentTrack.GroundTexture, padH: 0, padV: 0);
        }

        foreach (KeyValuePair<TrackMaterialId, PanelContainer> kv in _materialCards)
        {
            BmwMotorsportStyle.ApplyChoiceCardStyle(kv.Value, kv.Key == _controller.ActiveMaterial, padH: 0, padV: 0);
        }

        if (_undoBtn is not null) _undoBtn.Disabled = !_controller.CanUndo;
        if (_redoBtn is not null) _redoBtn.Disabled = !_controller.CanRedo;

        int gates = _controller.PlacedGateCount;
        if (_gateCountLabel is not null)
        {
            _gateCountLabel.Text = $"GATES: {gates} / 2 MIN TO RACE";
            _gateCountLabel.AddThemeColorOverride(
                "font_color",
                gates >= 2 ? BmwMotorsportStyle.SemanticSuccess : BmwMotorsportStyle.SemanticWarning);
        }

        PlacedTrackObject? selObj = FindSelectedObject();
        if (_selectedInfoLabel is not null)
        {
            _selectedInfoLabel.Text = selObj is not null
                ? string.Create(
                    CultureInfo.InvariantCulture,
                    $"SELECTED: {TrackBuilderController.GetObjectDisplayName(selObj.Type)}\nY={selObj.Position.Y:0.0}M  YAW={selObj.YawDeg:0}°  SCALE={selObj.Scale:0.0}X")
                : string.Create(
                    CultureInfo.InvariantCulture,
                    $"NEXT: {TrackBuilderController.GetObjectDisplayName(_controller.SelectedObjectType)}\nOFFSET=+{_controller.PlacementElevationOffsetM:0.0}M  YAW={_controller.PlacementYawDeg:0}°  SCALE={_controller.PlacementScale:0.0}X");
        }

        if (_paintStatusLabel is not null)
        {
            string activeMatName = TrackBuilderController.GetMaterialDisplayName(_controller.ActiveMaterial);
            _paintStatusLabel.Text = selObj is not null
                ? $"PAINTING: {TrackBuilderController.GetObjectDisplayName(selObj.Type)}\nCURRENT: {TrackBuilderController.GetMaterialDisplayName(selObj.Material)}"
                : $"DEFAULT BRUSH: {activeMatName}\nALT+CLICK AN OBJECT TO REPAINT IT";
        }

        RefreshSavedTrackDropdown();
    }

    private PlacedTrackObject? FindSelectedObject()
    {
        if (_controller is null || string.IsNullOrEmpty(_controller.SelectedInstanceId))
        {
            return null;
        }

        foreach (PlacedTrackObject obj in _controller.CurrentTrack.Objects)
        {
            if (string.Equals(obj.InstanceId, _controller.SelectedInstanceId, StringComparison.Ordinal))
            {
                return obj;
            }
        }

        return null;
    }

    private void RefreshSavedTrackDropdown()
    {
        if (_loadTrackDropdown is null || _controller is null)
        {
            return;
        }

        _loadTrackDropdown.Clear();
        _savedTrackIds.Clear();
        _loadTrackDropdown.AddItem("LOAD...");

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
        BuildRightDrawer();
        BuildBottomHotkeyBar();

        SelectDrawerTab(0);
        SetDrawerVisible(true);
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

        topWrapper.AddChild(BmwMotorsportStyle.CreateTricolorStripe(4f));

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
        title.CustomMinimumSize = new Vector2(118f, 0f);
        row.AddChild(title);

        _trackNameInput = new LineEdit
        {
            PlaceholderText = "TRACK NAME",
            Text = "Stadium Canvas",
            CustomMinimumSize = new Vector2(130f, 32f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _trackNameInput.TextChanged += text => _controller?.SetTrackName(text);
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
        }, 56f));

        _loadTrackDropdown = new OptionButton
        {
            CustomMinimumSize = new Vector2(116f, 32f),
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

        row.AddChild(CreateCompactButton("SAMPLE", () => _controller?.LoadSampleCourse(), 72f));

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

        _toggleDrawerBtn = CreateCompactButton("HIDE PANEL (H)", () => SetDrawerVisible(!_drawerVisible), 124f);
        row.AddChild(_toggleDrawerBtn);

        var exitBtn = BmwMotorsportStyle.CreateDangerButton("MENU", () => ExitToMenuRequested?.Invoke(), 32f);
        exitBtn.CustomMinimumSize = new Vector2(62f, 32f);
        row.AddChild(exitBtn);
    }

    private void BuildToastBanner()
    {
        _toastAnchor = new CenterContainer
        {
            AnchorLeft = 0f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 0f,
            OffsetLeft = 24f,
            OffsetTop = 64f,
            OffsetRight = -296f,
            OffsetBottom = 106f,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        AddChild(_toastAnchor);

        _toastBanner = new PanelContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _toastBanner.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceCardAlpha, BmwMotorsportStyle.MBlueDark, 16, 8));
        _toastAnchor.AddChild(_toastBanner);

        _toastLabel = BmwMotorsportStyle.CreateHeadingLabel("", 13, BmwMotorsportStyle.InkWhite);
        _toastLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _toastBanner.AddChild(_toastLabel);
    }

    private void BuildRightDrawer()
    {
        _rightDrawer = new PanelContainer
        {
            AnchorLeft = 1f,
            AnchorTop = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            OffsetLeft = -280f,
            OffsetTop = 54f,
            OffsetRight = 0f,
            OffsetBottom = -30f,
            MouseFilter = MouseFilterEnum.Stop,
        };
        _rightDrawer.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.MenuSideScrim, BmwMotorsportStyle.BorderHairline, 1, 12, 10));
        AddChild(_rightDrawer);

        var drawerCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        drawerCol.AddThemeConstantOverride("separation", 8);
        _rightDrawer.AddChild(drawerCol);

        // Compact Gate Counter Card
        var gateCard = new PanelContainer();
        gateCard.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateFlatBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.BorderHairline, 1, 10, 7));
        drawerCol.AddChild(gateCard);

        _gateCountLabel = BmwMotorsportStyle.CreateMonoLabel("GATES: 0 / 2 MIN TO RACE", 12, BmwMotorsportStyle.SemanticWarning, HorizontalAlignment.Center);
        gateCard.AddChild(_gateCountLabel);

        // 3 Crisp Top Tabs: BUILD | PAINT | GROUND
        var tabRow = new HBoxContainer();
        tabRow.AddThemeConstantOverride("separation", 4);
        drawerCol.AddChild(tabRow);

        for (int i = 0; i < DrawerTabNames.Length; i++)
        {
            int idx = i;
            Button tabBtn = BmwMotorsportStyle.CreateSelectableChip(DrawerTabNames[i], i == 0, () => SelectDrawerTab(idx), 34f);
            tabBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            tabBtn.AddThemeFontSizeOverride("font_size", 13);
            _drawerTabButtons[i] = tabBtn;
            tabRow.AddChild(tabBtn);
        }

        // Tab Body Host
        var bodyHost = new Control
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        drawerCol.AddChild(bodyHost);

        _drawerTabPages[0] = BuildBuildTab();
        _drawerTabPages[1] = BuildPaintTab();
        _drawerTabPages[2] = BuildGroundTab();

        foreach (Control page in _drawerTabPages)
        {
            BmwMotorsportStyle.SetFullRect(page);
            bodyHost.AddChild(page);
        }
    }

    private Control BuildBuildTab()
    {
        var outer = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        outer.AddThemeConstantOverride("separation", 8);

        var paletteScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        outer.AddChild(paletteScroll);

        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", 5);
        paletteScroll.AddChild(col);

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("GATES", 12));
        foreach (TrackObjectType type in GatePaletteOrder)
        {
            TrackObjectType captured = type;
            Button btn = BmwMotorsportStyle.CreateSelectableChip(
                TrackBuilderController.GetObjectDisplayName(captured),
                selected: captured == TrackObjectType.RaceGate,
                onPressed: () => _controller?.SetSelectedObjectType(captured),
                minHeight: 30f);
            btn.Alignment = HorizontalAlignment.Left;
            btn.AddThemeFontSizeOverride("font_size", 13);
            col.AddChild(btn);
            _objectButtons[captured] = btn;
        }

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("OBSTACLES", 12));
        foreach (TrackObjectType type in ObstaclePaletteOrder)
        {
            TrackObjectType captured = type;
            Button btn = BmwMotorsportStyle.CreateSelectableChip(
                TrackBuilderController.GetObjectDisplayName(captured),
                selected: false,
                onPressed: () => _controller?.SetSelectedObjectType(captured),
                minHeight: 30f);
            btn.Alignment = HorizontalAlignment.Left;
            btn.AddThemeFontSizeOverride("font_size", 13);
            col.AddChild(btn);
            _objectButtons[captured] = btn;
        }

        // Fixed Transform Controls Footer inside BUILD tab
        outer.AddChild(new HSeparator());

        var tfBox = new VBoxContainer();
        tfBox.AddThemeConstantOverride("separation", 5);
        outer.AddChild(tfBox);

        _selectedInfoLabel = BmwMotorsportStyle.CreateMonoLabel("NEXT: RACE GATE", 11, BmwMotorsportStyle.BodyText);
        _selectedInfoLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        tfBox.AddChild(_selectedInfoLabel);

        var rotRow = new HBoxContainer();
        rotRow.AddThemeConstantOverride("separation", 4);
        tfBox.AddChild(rotRow);
        rotRow.AddChild(CreateExpandMiniButton("-45°", () => _controller?.RotateSelected(-45f)));
        rotRow.AddChild(CreateExpandMiniButton("+15°", () => _controller?.RotateSelected(15f)));
        rotRow.AddChild(CreateExpandMiniButton("+45°", () => _controller?.RotateSelected(45f)));

        var elevScaleRow = new HBoxContainer();
        elevScaleRow.AddThemeConstantOverride("separation", 4);
        tfBox.AddChild(elevScaleRow);
        elevScaleRow.AddChild(CreateExpandMiniButton("Y -1M", () => _controller?.AdjustElevation(-1f)));
        elevScaleRow.AddChild(CreateExpandMiniButton("Y +1M", () => _controller?.AdjustElevation(1f)));
        elevScaleRow.AddChild(CreateExpandMiniButton("SC -", () => _controller?.AdjustScale(-0.1f)));
        elevScaleRow.AddChild(CreateExpandMiniButton("SC +", () => _controller?.AdjustScale(0.1f)));

        var deleteBtn = BmwMotorsportStyle.CreateDangerButton("DELETE SELECTED (DEL)", () => _controller?.DeleteSelected(), 30f);
        deleteBtn.AddThemeFontSizeOverride("font_size", 12);
        tfBox.AddChild(deleteBtn);

        return outer;
    }

    private Control BuildPaintTab()
    {
        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            Visible = false,
        };

        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", 7);
        scroll.AddChild(col);

        var statusCard = new PanelContainer();
        statusCard.AddThemeStyleboxOverride(
            "panel",
            BmwMotorsportStyle.CreateAccentLeftBox(BmwMotorsportStyle.SurfaceSoft, BmwMotorsportStyle.MBlueLight, 10, 8));
        _paintStatusLabel = BmwMotorsportStyle.CreateMonoLabel("DEFAULT BRUSH: DEFAULT", 11, BmwMotorsportStyle.InkWhite);
        _paintStatusLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        statusCard.AddChild(_paintStatusLabel);
        col.AddChild(statusCard);

        col.AddChild(BmwMotorsportStyle.CreateSectionHeader("SURFACE MATERIALS", 12));

        foreach ((TrackMaterialId mat, Color swatchColor) in MaterialPresets)
        {
            TrackMaterialId captured = mat;
            PanelContainer card = CreateSwatchCard(
                TrackBuilderController.GetMaterialDisplayName(captured),
                swatchColor,
                () => _controller?.SetActiveMaterial(captured, applyToSelected: true));
            col.AddChild(card);
            _materialCards[captured] = card;
        }

        return scroll;
    }

    private Control BuildGroundTab()
    {
        var outer = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            Visible = false,
        };
        outer.AddThemeConstantOverride("separation", 10);

        outer.AddChild(BmwMotorsportStyle.CreateSectionHeader("ARENA GROUND TEXTURE", 12));

        var listCol = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        listCol.AddThemeConstantOverride("separation", 8);
        outer.AddChild(listCol);

        foreach ((GroundTextureId ground, string subtitle) in GroundPresets)
        {
            GroundTextureId captured = ground;
            PanelContainer card = CreateGroundCard(
                TrackBuilderController.GetGroundDisplayName(captured),
                subtitle,
                () => _controller?.SetGroundTexture(captured));
            listCol.AddChild(card);
            _groundCards[captured] = card;
        }

        outer.AddChild(new HSeparator());

        Button clearBtn = BmwMotorsportStyle.CreateDangerButton("CLEAR TRACK", () => _controller?.ClearTrack(), 40f);
        outer.AddChild(clearBtn);

        return outer;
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
            "[WASD/QE] MOVE   [RMB] LOOK   [LMB] PLACE   [ALT+LMB] SELECT   [R] ROTATE   [H] PANEL   [CTRL+Z/Y] UNDO/REDO   [ESC] MENU",
            11,
            BmwMotorsportStyle.BodyText,
            HorizontalAlignment.Center);
        bottomPanel.AddChild(hotkeys);
    }

    private static PanelContainer CreateSwatchCard(string label, Color swatchColor, Action onPressed)
    {
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 36f),
        };
        BmwMotorsportStyle.ApplyChoiceCardStyle(card, selected: false, padH: 0, padV: 0);

        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_right", 10);
        margin.AddThemeConstantOverride("margin_top", 6);
        margin.AddThemeConstantOverride("margin_bottom", 6);
        card.AddChild(margin);

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 10);
        margin.AddChild(row);

        var swatch = new ColorRect
        {
            Color = swatchColor,
            CustomMinimumSize = new Vector2(18f, 18f),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        row.AddChild(swatch);

        var lbl = BmwMotorsportStyle.CreateHeadingLabel(label, 13, BmwMotorsportStyle.InkWhite);
        lbl.MouseFilter = MouseFilterEnum.Ignore;
        row.AddChild(lbl);

        var hit = new Button { Text = string.Empty, FocusMode = FocusModeEnum.All };
        hit.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        hit.AddThemeStyleboxOverride("hover", BmwMotorsportStyle.CreateFlatBox(new Color(1f, 1f, 1f, 0.06f), BmwMotorsportStyle.InkWhite, 1, 0, 0));
        hit.AddThemeStyleboxOverride("pressed", BmwMotorsportStyle.CreateFlatBox(new Color(0f, 0f, 0f, 0.20f), BmwMotorsportStyle.InkWhite, 1, 0, 0));
        hit.Pressed += onPressed;
        card.AddChild(hit);

        return card;
    }

    private static PanelContainer CreateGroundCard(string title, string subtitle, Action onPressed)
    {
        var card = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0f, 54f),
        };
        BmwMotorsportStyle.ApplyChoiceCardStyle(card, selected: false, padH: 0, padV: 0);

        var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_right", 10);
        margin.AddThemeConstantOverride("margin_top", 7);
        margin.AddThemeConstantOverride("margin_bottom", 7);
        card.AddChild(margin);

        var vbox = new VBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        vbox.AddThemeConstantOverride("separation", 2);
        margin.AddChild(vbox);

        var titleLbl = BmwMotorsportStyle.CreateHeadingLabel(title, 13, BmwMotorsportStyle.InkWhite);
        titleLbl.MouseFilter = MouseFilterEnum.Ignore;
        vbox.AddChild(titleLbl);

        var subLbl = BmwMotorsportStyle.CreateSubtleLabel(subtitle, 11, BmwMotorsportStyle.BodyText);
        subLbl.MouseFilter = MouseFilterEnum.Ignore;
        subLbl.ClipText = true;
        vbox.AddChild(subLbl);

        var hit = new Button { Text = string.Empty, FocusMode = FocusModeEnum.All };
        hit.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        hit.AddThemeStyleboxOverride("hover", BmwMotorsportStyle.CreateFlatBox(new Color(1f, 1f, 1f, 0.06f), BmwMotorsportStyle.InkWhite, 1, 0, 0));
        hit.AddThemeStyleboxOverride("pressed", BmwMotorsportStyle.CreateFlatBox(new Color(0f, 0f, 0f, 0.20f), BmwMotorsportStyle.InkWhite, 1, 0, 0));
        hit.Pressed += onPressed;
        card.AddChild(hit);

        return card;
    }

    private static Button CreateCompactButton(string text, Action onPressed, float minWidth)
    {
        Button btn = BmwMotorsportStyle.CreateSecondaryButton(text, onPressed, 32f);
        btn.CustomMinimumSize = new Vector2(minWidth, 32f);
        btn.AddThemeFontSizeOverride("font_size", 12);
        return btn;
    }

    private static Button CreateExpandMiniButton(string text, Action onPressed)
    {
        Button btn = BmwMotorsportStyle.CreateSecondaryButton(text, onPressed, 28f);
        btn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        btn.AddThemeFontSizeOverride("font_size", 12);
        return btn;
    }
}
