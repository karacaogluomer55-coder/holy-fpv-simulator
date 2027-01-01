using System;
using System.Collections.Generic;
using Godot;
using HolyFpv.Core.Race;
using HolyFpv.Godot.Maps;
using HolyFpv.Godot.Race;

namespace HolyFpv.Godot.Tests;

/// <summary>
/// Headless physics & race-course verification scene for BandoFactory.tscn.
/// Exits 0 with "MAP CLEARANCE VERIFIED" when all scene, collider, clearance, and RaceCourseManager checks pass.
/// </summary>
public partial class MapClearanceVerify : Node3D
{
    private const string MapScenePath = "res://Scenes/Maps/BandoFactory.tscn";
    private const float ClearanceSphereRadiusM = 1.2f;

    private Node3D? _mapInstance;
    private int _physicsFrames;
    private bool _verified;

    public override void _Ready()
    {
        PackedScene? packed = ResourceLoader.Load<PackedScene>(MapScenePath);
        if (packed is null)
        {
            GD.PrintErr($"[FAIL] Could not load {MapScenePath}");
            GetTree().Quit(1);
            return;
        }

        _mapInstance = packed.Instantiate<Node3D>();
        AddChild(_mapInstance);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_verified || _mapInstance is null)
        {
            return;
        }

        _physicsFrames++;
        // Allow 2 physics frames for all trimesh StaticBody3D shapes to register in PhysicsServer3D.
        if (_physicsFrames < 2)
        {
            return;
        }

        _verified = true;
        bool ok = RunAllChecks(_mapInstance);
        if (ok)
        {
            GD.Print("MAP CLEARANCE VERIFIED");
            GetTree().Quit(0);
        }
        else
        {
            GD.PrintErr("MAP CLEARANCE VERIFICATION FAILED");
            GetTree().Quit(1);
        }
    }

    private bool RunAllChecks(Node3D map)
    {
        var failures = new List<string>();
        PhysicsDirectSpaceState3D? spaceState = GetWorld3D()?.DirectSpaceState;
        if (spaceState is null)
        {
            GD.PrintErr("[FAIL] PhysicsDirectSpaceState3D is null.");
            return false;
        }

        // 1. Structural & collider generation check
        BandoMapColliders? colliders = map.GetNodeOrNull<BandoMapColliders>("StaticObstacles");
        if (colliders is null || colliders.GeneratedColliderCount < 5)
        {
            failures.Add($"Expected StaticObstacles BandoMapColliders with >= 5 trimesh colliders, got {colliders?.GeneratedColliderCount ?? 0}.");
        }
        else if (colliders.UpgradedPbrSurfaceCount < 10)
        {
            failures.Add($"Expected StaticObstacles BandoMapColliders to upgrade >= 10 PBR surfaces, got {colliders.UpgradedPbrSurfaceCount}.");
        }
        else
        {
            GD.Print($"[PASS] Trimesh static colliders generated on {colliders.GeneratedColliderCount} imported GLB meshes ({colliders.UpgradedPbrSurfaceCount} PBR surfaces upgraded).");
        }

        Marker3D? spawnPoint = map.GetNodeOrNull<Marker3D>("SpawnPoint");
        if (spawnPoint is null)
        {
            failures.Add("SpawnPoint Marker3D missing from BandoFactory.tscn.");
        }

        RaceCourseManager? raceManager = map.GetNodeOrNull<RaceCourseManager>("RaceCourseManager");
        if (raceManager is null)
        {
            failures.Add("RaceCourseManager node missing from BandoFactory.tscn.");
            ReportFailures(failures);
            return false;
        }

        if (raceManager.Course.Gates.Count != 14 || raceManager.GateVisuals.Count != 14)
        {
            failures.Add($"Expected 14 gates and 14 GateVisual instances, got {raceManager.Course.Gates.Count} / {raceManager.GateVisuals.Count}.");
        }
        else
        {
            int missingLedGates = 0;
            foreach (GateVisual gv in raceManager.GateVisuals)
            {
                if (gv.LedSurfaceCount <= 0)
                {
                    missingLedGates++;
                }
            }

            if (missingLedGates > 0)
            {
                failures.Add($"{missingLedGates} GateVisual node(s) failed to bind GateLedMaterial shader.");
            }
            else
            {
                GD.Print("[PASS] RaceCourseManager initialized all 14 GateVisual nodes with per-instance GateLedMaterial shaders.");
            }
        }

        // 2. Ground & Launchpad collider check (Y ~= 0.25m under launchpad, Y ~= 0.0m in open yard)
        var padRay = PhysicsRayQueryParameters3D.Create(new Vector3(0f, 3.0f, 20f), new Vector3(0f, -2.0f, 20f));
        var padHit = spaceState.IntersectRay(padRay);
        if (padHit.Count == 0)
        {
            failures.Add("No collider hit directly beneath Launchpad at (0, *, 20).");
        }
        else
        {
            Vector3 hitPos = (Vector3)padHit["position"];
            if (MathF.Abs(hitPos.Y - 0.25f) > 0.06f)
            {
                failures.Add($"Launchpad deck hit Y={hitPos.Y:F3}m, expected ~0.25m.");
            }
            else
            {
                GD.Print($"[PASS] Launchpad deck collider hit at Y={hitPos.Y:F3}m.");
            }
        }

        var yardRay = PhysicsRayQueryParameters3D.Create(new Vector3(12f, 3.0f, 24f), new Vector3(12f, -2.0f, 24f));
        var yardHit = spaceState.IntersectRay(yardRay);
        if (yardHit.Count == 0 || MathF.Abs(((Vector3)yardHit["position"]).Y) > 0.05f)
        {
            failures.Add("Open yard ground collider missing or not flush at Y=0.");
        }
        else
        {
            GD.Print($"[PASS] Ground arena collider hit at Y={((Vector3)yardHit["position"]).Y:F3}m.");
        }

        // Spawn transform & drone resting clearance check
        Transform3D spawnTf = raceManager.GetSpawnTransform();
        if (spawnTf.Origin.DistanceTo(new Vector3(0f, 0.38f, 20f)) > 0.01f || (-spawnTf.Basis.Z).Dot(Vector3.Forward) < 0.999f)
        {
            failures.Add($"GetSpawnTransform mismatch: origin={spawnTf.Origin}, forward={-spawnTf.Basis.Z}.");
        }
        else
        {
            int spawnHits = QuerySphereOverlapCount(spaceState, spawnTf.Origin, 0.11f);
            if (spawnHits > 0)
            {
                failures.Add($"SpawnPoint {spawnTf.Origin} overlaps {spawnHits} collider(s) within 0.11m radius.");
            }
            else
            {
                GD.Print($"[PASS] Launchpad spawn transform {spawnTf.Origin} facing -Z is clear above pad.");
            }
        }

        // 3. Solid obstacle colliders ACTIVE check (Factory wall, Silo tower, Container wall, Pipe wall)
        //    AND open portals/skylight/container/pipe interiors FLYABLE check!
        CheckRayMustHit(spaceState, new Vector3(-11.5f, 4.0f, -22.0f), new Vector3(-11.5f, 4.0f, -32.0f), "Factory South Solid Wall", failures);
        CheckRayMustMiss(spaceState, new Vector3(0.0f, 3.2f, -22.0f), new Vector3(0.0f, 3.2f, -32.0f), "Factory South Drive-In Bay Opening", failures);
        CheckRayMustMiss(spaceState, new Vector3(0.0f, 5.0f, -47.0f), new Vector3(0.0f, 22.0f, -47.0f), "Factory Roof Collapsed Skylight", failures);
        CheckRayMustHit(spaceState, new Vector3(32.0f, 15.0f, -32.0f), new Vector3(44.0f, 15.0f, -32.0f), "Bando Silo Tower Concrete Shaft", failures);

        // Yard Pipe Tunnel 1 at (16, 0, -11), yaw=+18 deg: check wall hit and open bore pass-through
        Transform3D pipe1Tf = new Transform3D(Basis.FromEuler(new Vector3(0f, Mathf.DegToRad(18f), 0f)), new Vector3(16f, 0f, -11f));
        CheckRayMustHit(spaceState, pipe1Tf * new Vector3(0f, 6.0f, 0f), pipe1Tf * new Vector3(0f, 4.0f, 0f), "Yard Pipe Tunnel Outer Concrete Shell", failures);
        CheckRayMustMiss(spaceState, pipe1Tf * new Vector3(0f, 2.45f, -6.0f), pipe1Tf * new Vector3(0f, 2.45f, 6.0f), "Yard Pipe Tunnel Open 4.2m Bore", failures);

        // Yard Container A (bottom) at (20, 0, 10), yaw=-20 deg: check roof hit and open pass-through interior
        Transform3D contATf = new Transform3D(Basis.FromEuler(new Vector3(0f, Mathf.DegToRad(-20f), 0f)), new Vector3(20f, 0f, 10f));
        CheckRayMustHit(spaceState, contATf * new Vector3(3.0f, 1.4f, 0f), contATf * new Vector3(0.5f, 1.4f, 0f), "Yard Container Side Steel Wall", failures);
        CheckRayMustMiss(spaceState, contATf * new Vector3(0f, 1.45f, -7.0f), contATf * new Vector3(0f, 1.45f, 7.0f), "Yard Container Open Interior Pass-Through", failures);

        // 4. ALL 14 gate centers unobstructed (radius = 1.2m sphere overlap == 0)
        var gates = raceManager.Course.Gates;
        for (int i = 0; i < gates.Count; i++)
        {
            var g = gates[i];
            Vector3 center = new(g.Center.X, g.Center.Y, g.Center.Z);
            int hits = QuerySphereOverlapCount(spaceState, center, ClearanceSphereRadiusM);
            if (hits > 0)
            {
                failures.Add($"Gate {i} center {center} has {hits} collider overlap(s) within {ClearanceSphereRadiusM:F1}m radius!");
            }
        }

        if (failures.Count == 0)
        {
            GD.Print($"[PASS] All 14 gate centers 100% unobstructed (0 overlaps in r={ClearanceSphereRadiusM:F1}m sphere).");
        }

        // 5. ALL 14 inter-gate flight lines (Gate i -> Gate (i+1)%14) + Launchpad takeoff corridor sphere-cast (r = 1.2m)
        int blockedSegments = 0;
        for (int i = 0; i < gates.Count; i++)
        {
            var g0 = gates[i];
            var g1 = gates[(i + 1) % gates.Count];
            Vector3 p0 = new(g0.Center.X, g0.Center.Y, g0.Center.Z);
            Vector3 p1 = new(g1.Center.X, g1.Center.Y, g1.Center.Z);
            float safeFrac = CastSphereMotionSafeFraction(spaceState, p0, p1, ClearanceSphereRadiusM);
            if (safeFrac < 0.999f)
            {
                blockedSegments++;
                failures.Add($"Flight corridor Gate {i} -> Gate {(i + 1) % gates.Count} ({p0} -> {p1}) blocked at fraction {safeFrac:F3} (r={ClearanceSphereRadiusM:F1}m)!");
            }
        }

        // Launchpad takeoff line (starting 1.55m above the 0.25m deck so r=1.2m clears the pad deck itself) -> Gate 0
        Vector3 takeoffStart = new(0f, 1.8f, 20f);
        Vector3 gate0Pos = new(gates[0].Center.X, gates[0].Center.Y, gates[0].Center.Z);
        float takeoffSafe = CastSphereMotionSafeFraction(spaceState, takeoffStart, gate0Pos, ClearanceSphereRadiusM);
        if (takeoffSafe < 0.999f)
        {
            blockedSegments++;
            failures.Add($"Launchpad takeoff corridor {takeoffStart} -> Gate 0 {gate0Pos} blocked at fraction {takeoffSafe:F3}!");
        }

        if (blockedSegments == 0)
        {
            GD.Print($"[PASS] All 14 inter-gate corridors + takeoff corridor 100% clear (r={ClearanceSphereRadiusM:F1}m sphere-cast).");
        }

        // 6. RaceCourseManager Time Trial lifecycle verification (Start -> Countdown -> Gate 0 -> Gate 1 -> Restart -> Stop)
        VerifyRaceCourseManager(raceManager, failures);

        if (failures.Count > 0)
        {
            ReportFailures(failures);
            return false;
        }

        return true;
    }

    private static void VerifyRaceCourseManager(RaceCourseManager manager, List<string> failures)
    {
        var passedSignalGates = new List<int>();
        manager.GatePassed += (gateIdx, _) => passedSignalGates.Add(gateIdx);

        manager.SetGatesVisible(false);
        if (manager.GatesVisible)
        {
            failures.Add("SetGatesVisible(false) failed to hide gates.");
        }

        manager.StartTimeTrial(RaceFormat.ThreeLapRace, "freestyle_5in", isStockRanked: true);
        if (manager.Session.State != RaceState.Countdown || !manager.GatesVisible)
        {
            failures.Add($"StartTimeTrial expected Countdown + GatesVisible=true, got {manager.Session.State}, visible={manager.GatesVisible}.");
            return;
        }

        Vector3 padPos = manager.GetSpawnTransform().Origin;
        // Tick through the 3.0s countdown
        for (int s = 0; s < 31; s++)
        {
            manager.UpdateDronePose(padPos, padPos, Quaternion.Identity, 0.1f);
        }

        if (manager.Session.State != RaceState.Running || manager.Session.NextGateIndex != 0)
        {
            failures.Add($"Expected Running with NextGateIndex=0 after countdown, got {manager.Session.State}, next={manager.Session.NextGateIndex}.");
            return;
        }

        // Cross Gate 0 at (0, 2.5, 12) facing -Z
        var r0 = manager.UpdateDronePose(new Vector3(0f, 2.5f, 14f), new Vector3(0f, 2.5f, 10f), Quaternion.Identity, 0.1f);
        if (!r0.GatePassed || r0.PassedGateIndex != 0 || manager.Session.NextGateIndex != 1)
        {
            failures.Add($"Gate 0 crossing failed: GatePassed={r0.GatePassed}, idx={r0.PassedGateIndex}, next={manager.Session.NextGateIndex}.");
            return;
        }

        // Cross Gate 1 at (0, 3.0, -8) facing -Z
        var r1 = manager.UpdateDronePose(new Vector3(0f, 3.0f, -6f), new Vector3(0f, 3.0f, -10f), Quaternion.Identity, 0.1f);
        if (!r1.GatePassed || r1.PassedGateIndex != 1 || manager.Session.NextGateIndex != 2)
        {
            failures.Add($"Gate 1 crossing failed: GatePassed={r1.GatePassed}, idx={r1.PassedGateIndex}, next={manager.Session.NextGateIndex}.");
            return;
        }

        if (passedSignalGates.Count != 2 || passedSignalGates[0] != 0 || passedSignalGates[1] != 1)
        {
            failures.Add($"GatePassed signal sequence mismatch: [{string.Join(", ", passedSignalGates)}].");
            return;
        }

        if (manager.GateVisuals[1].CurrentState != GateVisual.GateHighlightState.Passed ||
            manager.GateVisuals[2].CurrentState != GateVisual.GateHighlightState.ActiveNext)
        {
            failures.Add("GateVisual highlight states did not update to Passed (Gate 1) and ActiveNext (Gate 2).");
            return;
        }

        manager.RestartTimeTrial();
        if (manager.Session.State != RaceState.Countdown || manager.Session.NextGateIndex != 0 || manager.Session.ElapsedSec != 0f)
        {
            failures.Add($"RestartTimeTrial did not reset cleanly: state={manager.Session.State}, next={manager.Session.NextGateIndex}, elapsed={manager.Session.ElapsedSec}.");
            return;
        }

        manager.StopTimeTrial();
        if (manager.Session.State != RaceState.Idle)
        {
            failures.Add($"StopTimeTrial did not return to Idle (got {manager.Session.State}).");
            return;
        }

        // Verify GhostVisual instantiation, hologram shader playback, and visibility toggling
        GhostVisual? ghost = manager.GetNodeOrNull<GhostVisual>("GhostVisual");
        if (ghost is null)
        {
            failures.Add("GhostVisual child missing under RaceCourseManager.");
            return;
        }

        var sampleTrack = new GhostTrack
        {
            CourseId = BandoCourseData.CourseId,
            DronePresetId = "freestyle_5in",
            Format = RaceFormat.RollingHotlap,
            TotalTimeSec = 1.0f,
            Samples =
            {
                new GhostSample(0.0f, new System.Numerics.Vector3(0f, 2.5f, 12f), System.Numerics.Quaternion.Identity),
                new GhostSample(1.0f, new System.Numerics.Vector3(0f, 3.0f, -8f), System.Numerics.Quaternion.Identity),
            },
        };
        ghost.SetGhostVisible(true);
        ghost.SetGhostTrack(sampleTrack);
        ghost.UpdateTime(0.5f);
        if (!ghost.Visible || ghost.Position.DistanceTo(new Vector3(0f, 2.75f, 2f)) > 0.05f)
        {
            failures.Add($"GhostVisual interpolation mismatch: visible={ghost.Visible}, pos={ghost.Position}.");
            return;
        }

        ghost.SetGhostVisible(false);
        ghost.SetGhostTrack(null);

        GD.Print("[PASS] RaceCourseManager & GhostVisual Time Trial lifecycle (Start -> Countdown -> Gate 0 -> Gate 1 -> Restart -> Stop + Ghost) verified.");
    }

    private static int QuerySphereOverlapCount(PhysicsDirectSpaceState3D spaceState, Vector3 center, float radius)
    {
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = new SphereShape3D { Radius = radius },
            Transform = new Transform3D(Basis.Identity, center),
            CollideWithBodies = true,
            CollideWithAreas = false,
            CollisionMask = 1,
        };
        return spaceState.IntersectShape(query, 8).Count;
    }

    private static float CastSphereMotionSafeFraction(PhysicsDirectSpaceState3D spaceState, Vector3 from, Vector3 to, float radius)
    {
        var query = new PhysicsShapeQueryParameters3D
        {
            Shape = new SphereShape3D { Radius = radius },
            Transform = new Transform3D(Basis.Identity, from),
            Motion = to - from,
            CollideWithBodies = true,
            CollideWithAreas = false,
            CollisionMask = 1,
        };
        float[] result = spaceState.CastMotion(query);
        return result.Length >= 2 ? result[0] : 0f;
    }

    private static void CheckRayMustHit(PhysicsDirectSpaceState3D spaceState, Vector3 from, Vector3 to, string label, List<string> failures)
    {
        var hit = spaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to));
        if (hit.Count == 0)
        {
            failures.Add($"Solid collider check FAILED (expected HIT, got MISS): {label} ({from} -> {to}).");
        }
        else
        {
            GD.Print($"[PASS] Solid collider active: {label} hit at {(Vector3)hit["position"]}.");
        }
    }

    private static void CheckRayMustMiss(PhysicsDirectSpaceState3D spaceState, Vector3 from, Vector3 to, string label, List<string> failures)
    {
        var hit = spaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(from, to));
        if (hit.Count > 0)
        {
            failures.Add($"Flyable opening check FAILED (expected MISS, got HIT at {(Vector3)hit["position"]}): {label} ({from} -> {to}).");
        }
        else
        {
            GD.Print($"[PASS] Flyable opening unobstructed: {label}.");
        }
    }

    private static void ReportFailures(List<string> failures)
    {
        foreach (string msg in failures)
        {
            GD.PrintErr($"[FAIL] {msg}");
        }
    }
}
