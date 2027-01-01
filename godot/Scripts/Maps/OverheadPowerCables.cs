using System;
using Godot;

namespace HolyFpv.Godot.Maps;

/// <summary>
/// Builds sagging catenary overhead industrial power cables between yard light poles
/// and the Mega-Factory West eave in ONE merged shadowless ArrayMesh (1 draw call, 0 colliders).
/// </summary>
public partial class OverheadPowerCables : MeshInstance3D
{
    private const int SegmentsPerSpan = 14;
    private const int RadialSides = 5;
    private const float CableRadiusM = 0.042f;

    private static readonly (Vector3 Start, Vector3 End, float SagM)[] Spans =
    {
        // West yard perimeter feeder: LightPole_NW (-42, 17.85, -24) <-> LightPole_SW (-34, 17.85, 44) (twin parallel strands)
        (new Vector3(-42.55f, 17.78f, -24.0f), new Vector3(-34.55f, 17.78f, 44.0f), 2.55f),
        (new Vector3(-41.45f, 17.78f, -24.0f), new Vector3(-33.45f, 17.78f, 44.0f), 2.35f),

        // Short industrial roof drop: LightPole_NW -> Mega-Factory West roof corner eave
        (new Vector3(-42.45f, 17.78f, -24.0f), new Vector3(-53.20f, 17.65f, -28.0f), 0.72f),
        (new Vector3(-41.55f, 17.78f, -24.0f), new Vector3(-52.20f, 17.65f, -28.0f), 0.65f),

        // South yard high span: LightPole_SW (-34, 17.85, 44) <-> LightPole_Infield (18, 17.85, 28)
        (new Vector3(-34.0f, 17.78f, 43.55f), new Vector3(18.0f, 17.78f, 27.55f), 2.20f),
        (new Vector3(-34.0f, 17.78f, 44.45f), new Vector3(18.0f, 17.78f, 28.45f), 2.00f),

        // South-East yard span: LightPole_Infield (18, 17.85, 28) <-> LightPole_SE (56, 17.85, 44)
        (new Vector3(18.0f, 17.78f, 27.55f), new Vector3(56.0f, 17.78f, 43.55f), 1.85f),
        (new Vector3(18.0f, 17.78f, 28.45f), new Vector3(56.0f, 17.78f, 44.45f), 1.70f),
    };

    public override void _Ready()
    {
        CastShadow = ShadowCastingSetting.Off;
        VisibilityRangeEnd = 210f;
        VisibilityRangeFadeMode = VisibilityRangeFadeModeEnum.Disabled;

        if (Mesh is null)
        {
            Mesh = BuildMergedCableMesh();
        }

        if (MaterialOverride is null)
        {
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.09f, 0.10f, 0.11f),
                Metallic = 0.25f,
                Roughness = 0.78f,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.PerVertex,
            };
        }
    }

    private static ArrayMesh BuildMergedCableMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        Span<Vector3> prevRing = stackalloc Vector3[RadialSides];
        Span<Vector3> currRing = stackalloc Vector3[RadialSides];

        foreach ((Vector3 start, Vector3 end, float sagM) in Spans)
        {
            Vector3 chord = (end - start).Normalized();
            Vector3 sideAxis = chord.Cross(Vector3.Up);
            if (sideAxis.LengthSquared() < 1e-5f)
            {
                sideAxis = Vector3.Right;
            }
            else
            {
                sideAxis = sideAxis.Normalized();
            }

            for (int i = 0; i <= SegmentsPerSpan; i++)
            {
                float t = (float)i / SegmentsPerSpan;
                Vector3 center = start.Lerp(end, t);
                // Smooth parabolic catenary approximation: max sag at t = 0.5
                center.Y -= 4.0f * sagM * t * (1.0f - t);

                // Local tangent for clean tube cross-section orientation
                float tPrev = MathF.Max(0f, t - 0.02f);
                float tNext = MathF.Min(1f, t + 0.02f);
                Vector3 pPrev = start.Lerp(end, tPrev);
                pPrev.Y -= 4.0f * sagM * tPrev * (1.0f - tPrev);
                Vector3 pNext = start.Lerp(end, tNext);
                pNext.Y -= 4.0f * sagM * tNext * (1.0f - tNext);
                Vector3 tangent = (pNext - pPrev).Normalized();
                Vector3 upAxis = sideAxis.Cross(tangent).Normalized();

                for (int s = 0; s < RadialSides; s++)
                {
                    float ang = (MathF.Tau * s) / RadialSides;
                    Vector3 radial = (sideAxis * MathF.Cos(ang) + upAxis * MathF.Sin(ang)) * CableRadiusM;
                    currRing[s] = center + radial;
                }

                if (i > 0)
                {
                    for (int s = 0; s < RadialSides; s++)
                    {
                        int sn = (s + 1) % RadialSides;
                        Vector3 a = prevRing[s];
                        Vector3 b = prevRing[sn];
                        Vector3 c = currRing[sn];
                        Vector3 d = currRing[s];

                        Vector3 n1 = (b - a).Cross(d - a).Normalized();
                        st.SetNormal(n1);
                        st.AddVertex(a);
                        st.AddVertex(b);
                        st.AddVertex(c);

                        st.SetNormal(n1);
                        st.AddVertex(a);
                        st.AddVertex(c);
                        st.AddVertex(d);
                    }
                }

                currRing.CopyTo(prevRing);
            }
        }

        return st.Commit();
    }
}
