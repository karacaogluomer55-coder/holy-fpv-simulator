using System;
using Godot;

namespace HolyFpv.Godot.UI;

/// <summary>
/// Crisp 2D dual-stick live visualizer rendered on the bottom-center of the Betaflight OSD
/// and reused inside the Controller Calibration Wizard for real-time stick verification.
/// </summary>
public partial class StickOverlay : Control
{
    private const int TrailCapacity = 10;

    private readonly Vector2[] _leftTrail = new Vector2[TrailCapacity];
    private readonly Vector2[] _rightTrail = new Vector2[TrailCapacity];
    private int _trailCount;
    private int _trailHead;

    private float _leftX;
    private float _leftY;
    private float _rightX;
    private float _rightY;

    private float _boxSize = 64f;
    private float _boxGap = 16f;
    private bool _showLabels = true;

    public float BoxSize
    {
        get => _boxSize;
        set
        {
            _boxSize = value;
            SyncMinSize();
        }
    }

    public float BoxGap
    {
        get => _boxGap;
        set
        {
            _boxGap = value;
            SyncMinSize();
        }
    }

    public bool ShowLabels
    {
        get => _showLabels;
        set
        {
            _showLabels = value;
            SyncMinSize();
        }
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SyncMinSize();
    }

    private void SyncMinSize()
    {
        CustomMinimumSize = new Vector2((_boxSize * 2f) + _boxGap, _boxSize + (_showLabels ? 16f : 0f));
    }

    /// <summary>
    /// Updates both virtual stick dots.
    /// Left stick: throttle in [0, 1], yaw in [-1, 1].
    /// Right stick: roll in [-1, 1], pitch in [-1, 1] (+1 = pull stick back / nose up).
    /// </summary>
    public void UpdateSticks(float throttle01, float yaw, float roll, float pitch)
    {
        float safeThr = float.IsFinite(throttle01) ? Math.Clamp(throttle01, 0f, 1f) : 0f;
        float safeYaw = float.IsFinite(yaw) ? Math.Clamp(yaw, -1f, 1f) : 0f;
        float safeRoll = float.IsFinite(roll) ? Math.Clamp(roll, -1f, 1f) : 0f;
        float safePitch = float.IsFinite(pitch) ? Math.Clamp(pitch, -1f, 1f) : 0f;

        // Convert to normalized box coordinates in [-1, +1] where -1 Y is top and +1 Y is bottom.
        _leftX = safeYaw;
        _leftY = 1f - (safeThr * 2f);
        _rightX = safeRoll;
        _rightY = safePitch;

        _leftTrail[_trailHead] = new Vector2(_leftX, _leftY);
        _rightTrail[_trailHead] = new Vector2(_rightX, _rightY);
        _trailHead = (_trailHead + 1) % TrailCapacity;
        if (_trailCount < TrailCapacity)
        {
            _trailCount++;
        }

        QueueRedraw();
    }

    public void ClearTrail()
    {
        _trailCount = 0;
        _trailHead = 0;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float totalW = (BoxSize * 2f) + BoxGap;
        float startX = (Size.X - totalW) * 0.5f;
        float topY = 0f;

        var leftRect = new Rect2(startX, topY, BoxSize, BoxSize);
        var rightRect = new Rect2(startX + BoxSize + BoxGap, topY, BoxSize, BoxSize);

        DrawStickBox(leftRect, _leftX, _leftY, _leftTrail, "THR / YAW");
        DrawStickBox(rightRect, _rightX, _rightY, _rightTrail, "PIT / ROL");
    }

    private void DrawStickBox(Rect2 rect, float normX, float normY, Vector2[] trail, string caption)
    {
        // Dark translucent recessed box with 0px sharp 1px hairline border
        DrawRect(rect, new Color(0f, 0f, 0f, 0.52f), filled: true);
        DrawRect(rect, new Color(0.235f, 0.235f, 0.235f, 0.90f), filled: false, width: 1f);

        Vector2 center = rect.Position + (rect.Size * 0.5f);
        float half = (rect.Size.X * 0.5f) - 4f;

        // Subtle center guide crosshair
        Color guideColor = new(0.55f, 0.55f, 0.55f, 0.35f);
        DrawLine(new Vector2(rect.Position.X + 4f, center.Y), new Vector2(rect.End.X - 4f, center.Y), guideColor, 1f);
        DrawLine(new Vector2(center.X, rect.Position.Y + 4f), new Vector2(center.X, rect.End.Y - 4f), guideColor, 1f);

        // Trail dots
        for (int i = 0; i < _trailCount; i++)
        {
            int idx = (_trailHead - _trailCount + i + TrailCapacity) % TrailCapacity;
            float ageAlpha = ((float)(i + 1) / _trailCount) * 0.45f;
            Vector2 sample = trail[idx];
            Vector2 pos = new(center.X + (sample.X * half), center.Y + (sample.Y * half));
            DrawCircle(pos, 2.0f, new Color(0.11f, 0.41f, 0.83f, ageAlpha));
        }

        // Active stick dot
        Vector2 dotPos = new(center.X + (normX * half), center.Y + (normY * half));
        DrawCircle(dotPos, 4.5f, BmwMotorsportStyle.MBlueDark);
        DrawCircle(dotPos, 2.8f, BmwMotorsportStyle.InkWhite);

        if (ShowLabels)
        {
            Font font = BmwMotorsportStyle.GetMonoFont();
            int fontSize = BoxSize < 58f ? 9 : 10;
            DrawString(
                font,
                new Vector2(rect.Position.X - 6f, rect.End.Y + 12f),
                caption,
                HorizontalAlignment.Center,
                rect.Size.X + 12f,
                fontSize,
                new Color(0.82f, 0.85f, 0.88f, 0.90f));
        }
    }
}
