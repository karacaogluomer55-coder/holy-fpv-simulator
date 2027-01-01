using System;
using System.Globalization;
using Godot;

namespace HolyFpv.Godot.UI;

/// <summary>
/// Centralized BMW M Motorsport Design System tokens, StyleBox factories, and sharp 0px UI helpers.
/// </summary>
public static class BmwMotorsportStyle
{
    public const string ThemeResourcePath = "res://Assets/Themes/BmwMotorsportTheme.tres";

    // Core Surfaces
    public static readonly Color CanvasBlack = Color.FromHtml("#000000");
    public static readonly Color ScrimDark = new(0f, 0f, 0f, 0.72f);
    public static readonly Color MenuSideScrim = new(0f, 0f, 0f, 0.80f);
    public static readonly Color SurfaceCard = Color.FromHtml("#1a1a1a");
    public static readonly Color SurfaceCardAlpha = new(0.102f, 0.102f, 0.102f, 0.96f);
    public static readonly Color SurfaceElevated = Color.FromHtml("#262626");
    public static readonly Color SurfaceHover = Color.FromHtml("#333333");
    public static readonly Color SurfacePressed = Color.FromHtml("#111111");
    public static readonly Color SurfaceSoft = Color.FromHtml("#0d0d0d");

    // Hairlines
    public static readonly Color BorderHairline = Color.FromHtml("#3c3c3c");
    public static readonly Color BorderStrong = Color.FromHtml("#262626");

    // Typography Ink
    public static readonly Color InkWhite = Color.FromHtml("#ffffff");
    public static readonly Color BodyText = Color.FromHtml("#bbbbbb");
    public static readonly Color MutedText = Color.FromHtml("#7e7e7e");

    // BMW M Tricolor Signature (brand accent bars ONLY — never full CTA fills)
    public static readonly Color MBlueLight = Color.FromHtml("#0066b1");
    public static readonly Color MBlueDark = Color.FromHtml("#1c69d4");
    public static readonly Color MRed = Color.FromHtml("#e22718");

    // Semantic Status
    public static readonly Color SemanticWarning = Color.FromHtml("#f4b400");
    public static readonly Color SemanticSuccess = Color.FromHtml("#0fa336");
    public static readonly Color SemanticDanger = Color.FromHtml("#e22718");

    private static Theme? _cachedTheme;
    private static Font? _uiFont;
    private static Font? _uiBoldFont;
    private static Font? _monoFont;

    public static Font GetUiFont()
    {
        _uiFont ??= new SystemFont
        {
            FontNames = ["Segoe UI", "Inter", "Roboto", "Arial", "Liberation Sans"],
            FontWeight = 400,
        };
        return _uiFont;
    }

    public static Font GetUiBoldFont()
    {
        _uiBoldFont ??= new SystemFont
        {
            FontNames = ["Segoe UI", "Inter", "Roboto", "Arial", "Liberation Sans"],
            FontWeight = 700,
        };
        return _uiBoldFont;
    }

    public static Font GetMonoFont()
    {
        _monoFont ??= new SystemFont
        {
            FontNames = ["Cascadia Mono", "Consolas", "JetBrains Mono", "Courier New", "Liberation Mono"],
            FontWeight = 700,
        };
        return _monoFont;
    }

    public static Theme GetTheme()
    {
        if (_cachedTheme is not null)
        {
            return _cachedTheme;
        }

        Theme? loaded = ResourceLoader.Load<Theme>(ThemeResourcePath);
        Theme theme = loaded is not null ? (Theme)loaded.Duplicate(true) : new Theme();

        Font uiFont = GetUiFont();
        Font uiBold = GetUiBoldFont();
        theme.DefaultFont = uiFont;
        theme.DefaultFontSize = 14;

        // PanelContainer
        theme.SetStylebox("panel", "PanelContainer", CreateFlatBox(SurfaceCardAlpha, BorderHairline, 1, 16, 14));

        // Button
        theme.SetFont("font", "Button", uiBold);
        theme.SetFontSize("font_size", "Button", 14);
        theme.SetColor("font_color", "Button", InkWhite);
        theme.SetColor("font_hover_color", "Button", InkWhite);
        theme.SetColor("font_pressed_color", "Button", InkWhite);
        theme.SetColor("font_focus_color", "Button", InkWhite);
        theme.SetColor("font_disabled_color", "Button", MutedText);
        theme.SetStylebox("normal", "Button", CreateFlatBox(SurfaceElevated, BorderHairline, 1, 16, 10));
        theme.SetStylebox("hover", "Button", CreateAccentLeftBox(SurfaceHover, MBlueDark, 14, 10));
        theme.SetStylebox("focus", "Button", CreateAccentLeftBox(SurfaceHover, InkWhite, 14, 10));
        theme.SetStylebox("pressed", "Button", CreateAccentLeftBox(SurfacePressed, InkWhite, 14, 10));
        theme.SetStylebox("disabled", "Button", CreateFlatBox(SurfaceSoft, BorderStrong, 1, 16, 10));

        // CheckButton & CheckBox
        theme.SetFont("font", "CheckButton", uiBold);
        theme.SetFontSize("font_size", "CheckButton", 14);
        theme.SetColor("font_color", "CheckButton", BodyText);
        theme.SetColor("font_hover_color", "CheckButton", InkWhite);
        theme.SetColor("font_pressed_color", "CheckButton", InkWhite);
        theme.SetColor("font_hover_pressed_color", "CheckButton", InkWhite);
        theme.SetColor("font_focus_color", "CheckButton", InkWhite);
        theme.SetColor("font_disabled_color", "CheckButton", MutedText);
        theme.SetStylebox("normal", "CheckButton", CreateFlatBox(SurfaceSoft, BorderHairline, 1, 14, 9));
        theme.SetStylebox("hover", "CheckButton", CreateFlatBox(SurfaceElevated, BorderHairline, 1, 14, 9));
        theme.SetStylebox("pressed", "CheckButton", CreateCheckButtonOnBox(SurfaceSoft, MBlueDark, 14, 9));
        theme.SetStylebox("hover_pressed", "CheckButton", CreateCheckButtonOnBox(SurfaceElevated, MBlueDark, 14, 9));
        theme.SetStylebox("focus", "CheckButton", CreateFlatBox(SurfaceElevated, MBlueDark, 1, 14, 9));
        theme.SetStylebox("disabled", "CheckButton", CreateFlatBox(SurfaceSoft, BorderStrong, 1, 14, 9));

        theme.SetFont("font", "CheckBox", uiFont);
        theme.SetFontSize("font_size", "CheckBox", 14);
        theme.SetColor("font_color", "CheckBox", BodyText);
        theme.SetColor("font_hover_color", "CheckBox", InkWhite);
        theme.SetColor("font_pressed_color", "CheckBox", InkWhite);

        // LineEdit
        theme.SetFont("font", "LineEdit", uiFont);
        theme.SetFontSize("font_size", "LineEdit", 14);
        theme.SetColor("font_color", "LineEdit", InkWhite);
        theme.SetColor("font_placeholder_color", "LineEdit", MutedText);
        theme.SetColor("caret_color", "LineEdit", InkWhite);
        theme.SetStylebox("normal", "LineEdit", CreateFlatBox(SurfaceSoft, BorderHairline, 1, 12, 8));
        theme.SetStylebox("focus", "LineEdit", CreateFlatBox(SurfaceSoft, InkWhite, 1, 12, 8));

        // HSlider
        theme.SetStylebox("slider", "HSlider", CreateFlatBox(SurfaceSoft, BorderHairline, 1, 0, 3));
        theme.SetStylebox("grabber_area", "HSlider", CreateFlatBox(MBlueDark, MBlueDark, 0, 0, 3));
        theme.SetStylebox("grabber_area_highlight", "HSlider", CreateFlatBox(InkWhite, InkWhite, 0, 0, 3));

        // ProgressBar
        theme.SetStylebox("background", "ProgressBar", CreateFlatBox(SurfaceSoft, BorderHairline, 1, 0, 0));
        theme.SetStylebox("fill", "ProgressBar", CreateFlatBox(MBlueDark, MBlueDark, 0, 0, 0));

        // TabContainer
        theme.SetFont("font", "TabContainer", uiBold);
        theme.SetFontSize("font_size", "TabContainer", 14);
        theme.SetColor("font_selected_color", "TabContainer", InkWhite);
        theme.SetColor("font_unselected_color", "TabContainer", BodyText);
        theme.SetColor("font_hovered_color", "TabContainer", InkWhite);
        theme.SetStylebox("panel", "TabContainer", CreateFlatBox(SurfaceSoft, BorderHairline, 1, 18, 16));
        theme.SetStylebox("tab_selected", "TabContainer", CreateUnderlineBox(SurfaceCard, MBlueDark, 18, 12));
        theme.SetStylebox("tab_unselected", "TabContainer", CreateFlatBox(SurfaceSoft, BorderStrong, 1, 18, 12));
        theme.SetStylebox("tab_hovered", "TabContainer", CreateFlatBox(SurfaceElevated, BorderHairline, 1, 18, 12));

        // Label
        theme.SetFont("font", "Label", uiFont);
        theme.SetColor("font_color", "Label", InkWhite);

        // HSeparator
        theme.SetStylebox("separator", "HSeparator", new StyleBoxLine
        {
            Color = BorderHairline,
            Thickness = 1,
        });

        _cachedTheme = theme;
        return _cachedTheme;
    }

    public static StyleBoxFlat CreateFlatBox(
        Color bgColor,
        Color borderColor,
        int borderWidth = 1,
        int padH = 14,
        int padV = 10)
    {
        return new StyleBoxFlat
        {
            BgColor = bgColor,
            BorderColor = borderColor,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = 0,
            CornerRadiusTopRight = 0,
            CornerRadiusBottomRight = 0,
            CornerRadiusBottomLeft = 0,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV,
        };
    }

    public static StyleBoxFlat CreateAccentLeftBox(Color bgColor, Color accentColor, int padH = 14, int padV = 10)
    {
        return new StyleBoxFlat
        {
            BgColor = bgColor,
            BorderColor = accentColor,
            BorderWidthLeft = 3,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 0,
            CornerRadiusTopRight = 0,
            CornerRadiusBottomRight = 0,
            CornerRadiusBottomLeft = 0,
            ContentMarginLeft = padH,
            ContentMarginRight = padH + 2,
            ContentMarginTop = padV,
            ContentMarginBottom = padV,
        };
    }

    private static StyleBoxFlat CreateCheckButtonOnBox(Color bgColor, Color leftAccent, int padH = 14, int padV = 9)
    {
        return new StyleBoxFlat
        {
            BgColor = bgColor,
            BorderColor = leftAccent,
            BorderWidthLeft = 3,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 0,
            CornerRadiusTopRight = 0,
            CornerRadiusBottomRight = 0,
            CornerRadiusBottomLeft = 0,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV,
        };
    }

    public static StyleBoxFlat CreateUnderlineBox(Color bgColor, Color underlineColor, int padH = 16, int padV = 10)
    {
        return new StyleBoxFlat
        {
            BgColor = bgColor,
            BorderColor = underlineColor,
            BorderWidthLeft = 0,
            BorderWidthTop = 0,
            BorderWidthRight = 0,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 0,
            CornerRadiusTopRight = 0,
            CornerRadiusBottomRight = 0,
            CornerRadiusBottomLeft = 0,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV,
        };
    }

    /// <summary>
    /// Creates the signature 3-band BMW M tricolor divider stripe (#0066b1 -> #1c69d4 -> #e22718).
    /// </summary>
    public static Control CreateTricolorStripe(float thickness = 4f, bool vertical = false)
    {
        BoxContainer container = vertical
            ? new VBoxContainer { CustomMinimumSize = new Vector2(thickness, 0f) }
            : new HBoxContainer { CustomMinimumSize = new Vector2(0f, thickness) };
        container.AddThemeConstantOverride("separation", 0);
        container.SizeFlagsHorizontal = vertical ? Control.SizeFlags.ShrinkBegin : Control.SizeFlags.ExpandFill;
        container.SizeFlagsVertical = vertical ? Control.SizeFlags.ExpandFill : Control.SizeFlags.ShrinkBegin;
        container.MouseFilter = Control.MouseFilterEnum.Ignore;

        Color[] colors = [MBlueLight, MBlueDark, MRed];
        foreach (Color color in colors)
        {
            var rect = new ColorRect
            {
                Color = color,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            container.AddChild(rect);
        }

        return container;
    }

    public static Button CreatePrimaryButton(string label, Action onPressed, float minHeight = 42f)
    {
        var btn = new Button
        {
            Text = label.ToUpperInvariant(),
            CustomMinimumSize = new Vector2(0f, minHeight),
            FocusMode = Control.FocusModeEnum.All,
            Alignment = HorizontalAlignment.Left,
        };
        btn.AddThemeStyleboxOverride("normal", CreateAccentLeftBox(SurfaceElevated, InkWhite, 16, 10));
        btn.AddThemeStyleboxOverride("hover", CreateAccentLeftBox(SurfaceHover, MBlueDark, 16, 10));
        btn.AddThemeStyleboxOverride("pressed", CreateAccentLeftBox(SurfacePressed, MRed, 16, 10));
        btn.Pressed += onPressed;
        return btn;
    }

    public static Button CreateSecondaryButton(string label, Action onPressed, float minHeight = 38f, HorizontalAlignment align = HorizontalAlignment.Center)
    {
        var btn = new Button
        {
            Text = label.ToUpperInvariant(),
            CustomMinimumSize = new Vector2(0f, minHeight),
            FocusMode = Control.FocusModeEnum.All,
            Alignment = align,
        };
        btn.AddThemeStyleboxOverride("normal", CreateFlatBox(SurfaceCard, BorderHairline, 1, 14, 8));
        btn.AddThemeStyleboxOverride("hover", CreateFlatBox(SurfaceHover, InkWhite, 1, 14, 8));
        btn.AddThemeStyleboxOverride("pressed", CreateFlatBox(SurfacePressed, InkWhite, 1, 14, 8));
        btn.Pressed += onPressed;
        return btn;
    }

    public static Button CreateDangerButton(string label, Action onPressed, float minHeight = 38f)
    {
        var btn = new Button
        {
            Text = label.ToUpperInvariant(),
            CustomMinimumSize = new Vector2(0f, minHeight),
            FocusMode = Control.FocusModeEnum.All,
        };
        btn.AddThemeStyleboxOverride("normal", CreateFlatBox(SurfaceCard, SemanticDanger, 1, 14, 8));
        btn.AddThemeStyleboxOverride("hover", CreateFlatBox(new Color(0.28f, 0.08f, 0.08f), SemanticDanger, 1, 14, 8));
        btn.AddThemeStyleboxOverride("pressed", CreateFlatBox(SurfacePressed, SemanticDanger, 1, 14, 8));
        btn.Pressed += onPressed;
        return btn;
    }

    public static Button CreateSelectableChip(string label, bool selected, Action onPressed, float minHeight = 34f)
    {
        var btn = new Button
        {
            Text = label.ToUpperInvariant(),
            CustomMinimumSize = new Vector2(0f, minHeight),
            FocusMode = Control.FocusModeEnum.All,
        };
        ApplyChipSelectedStyle(btn, selected);
        btn.Pressed += onPressed;
        return btn;
    }

    public static void ApplyChipSelectedStyle(Button btn, bool selected)
    {
        if (selected)
        {
            btn.AddThemeStyleboxOverride("normal", CreateUnderlineBox(SurfaceElevated, MBlueDark, 12, 6));
            btn.AddThemeStyleboxOverride("hover", CreateUnderlineBox(SurfaceHover, InkWhite, 12, 6));
            btn.AddThemeColorOverride("font_color", InkWhite);
        }
        else
        {
            btn.AddThemeStyleboxOverride("normal", CreateFlatBox(SurfaceSoft, BorderHairline, 1, 12, 6));
            btn.AddThemeStyleboxOverride("hover", CreateFlatBox(SurfaceElevated, BorderHairline, 1, 12, 6));
            btn.AddThemeColorOverride("font_color", BodyText);
        }
    }

    public static void ApplyLeftRailTabStyle(Button btn, bool active)
    {
        btn.Alignment = HorizontalAlignment.Left;
        btn.AddThemeFontOverride("font", GetUiBoldFont());
        btn.AddThemeFontSizeOverride("font_size", 15);
        if (active)
        {
            btn.AddThemeStyleboxOverride("normal", CreateAccentLeftBox(SurfaceElevated, MBlueDark, 16, 12));
            btn.AddThemeStyleboxOverride("hover", CreateAccentLeftBox(SurfaceHover, MBlueDark, 16, 12));
            btn.AddThemeStyleboxOverride("pressed", CreateAccentLeftBox(SurfaceElevated, InkWhite, 16, 12));
            btn.AddThemeColorOverride("font_color", InkWhite);
            btn.AddThemeColorOverride("font_hover_color", InkWhite);
        }
        else
        {
            btn.AddThemeStyleboxOverride("normal", CreateFlatBox(SurfaceSoft, BorderStrong, 0, 18, 12));
            btn.AddThemeStyleboxOverride("hover", CreateFlatBox(SurfaceCard, BorderHairline, 0, 18, 12));
            btn.AddThemeStyleboxOverride("pressed", CreateFlatBox(SurfacePressed, BorderHairline, 0, 18, 12));
            btn.AddThemeColorOverride("font_color", BodyText);
            btn.AddThemeColorOverride("font_hover_color", InkWhite);
        }
    }

    public static void ApplyStepPillStyle(Button btn, bool active, bool completed)
    {
        btn.AddThemeFontOverride("font", GetUiBoldFont());
        btn.AddThemeFontSizeOverride("font_size", 12);
        if (active)
        {
            btn.AddThemeStyleboxOverride("normal", CreateUnderlineBox(SurfaceElevated, MBlueDark, 12, 8));
            btn.AddThemeStyleboxOverride("hover", CreateUnderlineBox(SurfaceHover, InkWhite, 12, 8));
            btn.AddThemeColorOverride("font_color", InkWhite);
        }
        else if (completed)
        {
            btn.AddThemeStyleboxOverride("normal", CreateFlatBox(SurfaceSoft, SemanticSuccess, 1, 12, 8));
            btn.AddThemeStyleboxOverride("hover", CreateFlatBox(SurfaceElevated, InkWhite, 1, 12, 8));
            btn.AddThemeColorOverride("font_color", InkWhite);
        }
        else
        {
            btn.AddThemeStyleboxOverride("normal", CreateFlatBox(SurfaceSoft, BorderHairline, 1, 12, 8));
            btn.AddThemeStyleboxOverride("hover", CreateFlatBox(SurfaceElevated, BorderHairline, 1, 12, 8));
            btn.AddThemeColorOverride("font_color", MutedText);
        }
    }

    public static void ApplyChoiceCardStyle(PanelContainer card, bool selected, int padH = 16, int padV = 12)
    {
        if (selected)
        {
            card.AddThemeStyleboxOverride("panel", CreateAccentLeftBox(SurfaceElevated, MBlueDark, padH, padV));
        }
        else
        {
            card.AddThemeStyleboxOverride("panel", CreateFlatBox(SurfaceSoft, BorderHairline, 1, padH, padV));
        }
    }

    public static Label CreateHeadingLabel(string text, int fontSize = 22, Color? color = null)
    {
        var label = new Label
        {
            Text = text.ToUpperInvariant(),
            VerticalAlignment = VerticalAlignment.Center,
        };
        label.AddThemeFontOverride("font", GetUiBoldFont());
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color ?? InkWhite);
        return label;
    }

    public static Label CreateSubtleLabel(string text, int fontSize = 12, Color? color = null)
    {
        var label = new Label
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
        };
        label.AddThemeFontOverride("font", GetUiFont());
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color ?? BodyText);
        return label;
    }

    public static Label CreateMonoLabel(string text, int fontSize = 14, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = align,
            VerticalAlignment = VerticalAlignment.Center,
        };
        label.AddThemeFontOverride("font", GetMonoFont());
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color ?? InkWhite);
        return label;
    }

    public static Label CreateOsdLabel(int fontSize = 15, HorizontalAlignment align = HorizontalAlignment.Left, Color? color = null)
    {
        var label = new Label
        {
            HorizontalAlignment = align,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontOverride("font", GetMonoFont());
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color ?? InkWhite);
        label.AddThemeColorOverride("font_outline_color", CanvasBlack);
        label.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.90f));
        label.AddThemeConstantOverride("outline_size", 2);
        label.AddThemeConstantOverride("shadow_offset_x", 1);
        label.AddThemeConstantOverride("shadow_offset_y", 1);
        return label;
    }

    public static Control CreateSectionHeader(string title, int fontSize = 12)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 5);

        var lbl = CreateHeadingLabel(title, fontSize, BodyText);
        box.AddChild(lbl);
        box.AddChild(new HSeparator());
        return box;
    }

    public static PanelContainer CreateSpecCell(string caption, out Label valueLabel)
    {
        var cell = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        cell.AddThemeStyleboxOverride("panel", CreateFlatBox(SurfaceSoft, BorderStrong, 1, 12, 10));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 3);
        cell.AddChild(vbox);

        valueLabel = CreateMonoLabel("--", 16, InkWhite);
        vbox.AddChild(valueLabel);

        var cap = CreateHeadingLabel(caption, 11, MutedText);
        vbox.AddChild(cap);

        return cell;
    }

    public static HBoxContainer CreateLabeledSlider(
        string labelText,
        float min,
        float max,
        float step,
        string valueFormat,
        Action<float> onValueChanged,
        out HSlider slider,
        out Label valueLabel,
        float labelWidth = 175f,
        int fontSize = 14,
        string valueSuffix = "")
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);

        var nameLbl = CreateSubtleLabel(labelText, fontSize, BodyText);
        nameLbl.CustomMinimumSize = new Vector2(labelWidth, 0f);
        row.AddChild(nameLbl);

        var hSlider = new HSlider
        {
            MinValue = min,
            MaxValue = max,
            Step = step,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        row.AddChild(hSlider);

        var valLbl = CreateMonoLabel(min.ToString(valueFormat, CultureInfo.InvariantCulture) + valueSuffix, fontSize, InkWhite, HorizontalAlignment.Right);
        valLbl.CustomMinimumSize = new Vector2(78f, 0f);
        row.AddChild(valLbl);

        hSlider.ValueChanged += raw =>
        {
            float v = (float)raw;
            valLbl.Text = v.ToString(valueFormat, CultureInfo.InvariantCulture) + valueSuffix;
            onValueChanged(v);
        };

        slider = hSlider;
        valueLabel = valLbl;
        return row;
    }

    public static void SetFullRect(Control control)
    {
        control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        control.OffsetLeft = 0f;
        control.OffsetTop = 0f;
        control.OffsetRight = 0f;
        control.OffsetBottom = 0f;
    }

    public static ColorRect CreateScrimOverlay(Color? color = null)
    {
        var scrim = new ColorRect
        {
            Color = color ?? ScrimDark,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        SetFullRect(scrim);
        return scrim;
    }
}
