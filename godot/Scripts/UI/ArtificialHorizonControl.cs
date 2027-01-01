using System;
using Godot;

namespace HolyFpv.Godot.UI;

/// <summary>
/// Crisp Betaflight center crosshair and rotating/pitching artificial horizon ladder.
/// </summary>
public partial class ArtificialHorizonControl : Control
{
    private float _rollRad;
    private float _pitchRad;
    private bool _showHorizonLines = true;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
    }

    public void UpdateAttitude(Basis droneBasis, bool showHorizonLines)
    {
        // Right-handed Y-up (-Z forward, +Y up, +X right)
        Vector3 forward = (-droneBasis.Z).Normalized();
        Vector3 right = droneBasis.X.Normalized();
        Vector3 up = droneBasis.Y.Normalized();

        _pitchRad = MathF.Asin(Math.Clamp(forward.Y, -1f, 1f));
        _rollRad = MathF.Atan2(right.Y, up.Y);
        _showHorizonLines = showHorizonLines;

        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 center = Size * 0.5f;

        if (_showHorizonLines)
        {
            DrawHorizonLadder(center);
        }

        DrawCenterCrosshair(center);
    }

    private void DrawHorizonLadder(Vector2 center)
    {
        // Pixels per degree of pitch
        const float pxPerDeg = 2.6f;
        float pitchDeg = Mathf.RadToDeg(_pitchRad);
        float cosR = MathF.Cos(-_rollRad);
        float sinR = MathF.Sin(-_rollRad);

        Vector2 RotateLocal(float lx, float ly) =>
            new(center.X + (lx * cosR) - (ly * sinR), center.Y + (lx * sinR) + (ly * cosR));

        // Draw horizon (0 deg) and +/- 15, +/- 30 deg pitch bars
        int[] marks = [-30, -15, 0, 15, 30];
        foreach (int deg in marks)
        {
            float yOffset = (pitchDeg - deg) * pxPerDeg;
            if (MathF.Abs(yOffset) > 125f)
            {
                continue;
            }

            bool isZero = deg == 0;
            float innerGap = isZero ? 22f : 34f;
            float outerSpan = isZero ? 68f : 56f;
            float alpha = isZero ? 0.72f : 0.42f;
            Color lineColor = new(1f, 1f, 1f, alpha);
            Color outlineColor = new(0f, 0f, 0f, alpha * 0.85f);

            Vector2 l1 = RotateLocal(-outerSpan, yOffset);
            Vector2 l2 = RotateLocal(-innerGap, yOffset);
            Vector2 r1 = RotateLocal(innerGap, yOffset);
            Vector2 r2 = RotateLocal(outerSpan, yOffset);

            DrawOutlinedLine(l1, l2, lineColor, outlineColor, isZero ? 1.8f : 1.2f);
            DrawOutlinedLine(r1, r2, lineColor, outlineColor, isZero ? 1.8f : 1.2f);
        }
    }

    private void DrawCenterCrosshair(Vector2 center)
    {
        Color white = new(1f, 1f, 1f, 0.88f);
        Color black = new(0f, 0f, 0f, 0.85f);

        // Left & right Betaflight sight brackets
        DrawOutlinedLine(center + new Vector2(-14f, 0f), center + new Vector2(-5f, 0f), white, black, 2f);
        DrawOutlinedLine(center + new Vector2(5f, 0f), center + new Vector2(14f, 0f), white, black, 2f);
        DrawOutlinedLine(center + new Vector2(0f, 5f), center + new Vector2(0f, 10f), white, black, 2f);

        // Center aiming pip
        DrawCircle(center, 2.5f, black);
        DrawCircle(center, 1.5f, white);
    }

    private void DrawOutlinedLine(Vector2 a, Vector2 b, Color fg, Color bg, float width)
    {
        DrawLine(a, b, bg, width + 2f, antialiased: true);
        DrawLine(a, b, fg, width, antialiased: true);
    }
}
