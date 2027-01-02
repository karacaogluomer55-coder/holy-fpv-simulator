using System;
using System.Collections.Generic;
using Godot;
using HolyFpv.Core.Components;
using HolyFpv.Core.Physics;

namespace HolyFpv.Godot.Simulation;

/// <summary>
/// Assembles a live, modular 3D FPV quadcopter <see cref="Node3D"/> hierarchy from any
/// 6-component <see cref="DroneBuildSpec"/> (Frame, FC+ESC Stack, 4 Motors, 4 Propellers,
/// Battery, and Camera/VTX module) using cached <see cref="PackedScene"/> assets for
/// instantaneous, stutter-free hot-swapping in the Drone Workbench.
/// </summary>
public static class ModularDroneAssembler
{
    private const float InvSqrt2 = 0.70710678f;

    private static readonly string[] MotorNodeNames = ["Motor_FL", "Motor_FR", "Motor_RL", "Motor_RR"];
    private static readonly string[] PropNodeNames = ["Prop_FL", "Prop_FR", "Prop_RL", "Prop_RR"];

    // Subtle per-corner disarmed blade yaw stagger so propellers look natural when stationary.
    private static readonly float[] InitialPropYawRad = [0.0f, 0.52f, 0.26f, 0.78f];

    // Quad-X corner signs in Godot body space (-Z forward, +X right): 0=FL, 1=FR, 2=RL, 3=RR.
    private static readonly (float SignX, float SignZ)[] CornerSigns =
    [
        (-1f, -1f),
        (+1f, -1f),
        (-1f, +1f),
        (+1f, +1f),
    ];

    private static readonly Dictionary<string, PackedScene> SceneCache = new(StringComparer.Ordinal);

    /// <summary>
    /// Computes a canonical composite cache key for the resolved 6 hardware component IDs.
    /// </summary>
    public static string BuildKey(DroneBuildSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);

        DroneFrameSpec frame = DroneComponentCatalog.GetFrame(spec.FrameId);
        FcEscStackSpec stack = DroneComponentCatalog.GetStack(spec.StackId);
        MotorSpec motor = DroneComponentCatalog.GetMotor(spec.MotorId);
        PropellerSpec prop = DroneComponentCatalog.GetPropeller(spec.PropId);
        BatterySpec battery = DroneComponentCatalog.GetBattery(spec.BatteryId);
        CameraVtxSpec camVtx = DroneComponentCatalog.GetCameraVtx(spec.CameraVtxId);

        return $"{frame.Id}|{stack.Id}|{motor.Id}|{prop.Id}|{battery.Id}|{camVtx.Id}";
    }

    /// <summary>
    /// Builds a clean <see cref="Node3D"/> named <c>ModularDroneAssembly</c> containing all
    /// snapped hardware parts, or returns <c>null</c> if any critical GLB fails to load.
    /// </summary>
    public static Node3D? Assemble(DroneBuildSpec spec) => Assemble(spec, out _);

    /// <summary>
    /// Builds a clean <see cref="Node3D"/> named <c>ModularDroneAssembly</c> containing all
    /// 12 instantiated hardware parts (1 frame, 1 FC/ESC stack, 4 motors, 4 propellers,
    /// 1 battery, and 1 camera/VTX module), or returns <c>null</c> if any critical GLB fails to load.
    /// </summary>
    public static Node3D? Assemble(DroneBuildSpec spec, out int componentCount)
    {
        ArgumentNullException.ThrowIfNull(spec);
        componentCount = 0;

        DroneFrameSpec frame = DroneComponentCatalog.GetFrame(spec.FrameId);
        FcEscStackSpec stack = DroneComponentCatalog.GetStack(spec.StackId);
        MotorSpec motor = DroneComponentCatalog.GetMotor(spec.MotorId);
        PropellerSpec prop = DroneComponentCatalog.GetPropeller(spec.PropId);
        BatterySpec battery = DroneComponentCatalog.GetBattery(spec.BatteryId);
        CameraVtxSpec camVtx = DroneComponentCatalog.GetCameraVtx(spec.CameraVtxId);

        PackedScene? frameScene = TryLoadPackedScene(frame.ModelPath);
        PackedScene? stackScene = TryLoadPackedScene(stack.ModelPath);
        PackedScene? motorScene = TryLoadPackedScene(motor.ModelPath);
        PackedScene? propScene = TryLoadPackedScene(prop.ModelPath);
        PackedScene? batteryScene = TryLoadPackedScene(battery.ModelPath);
        PackedScene? camVtxScene = TryLoadPackedScene(camVtx.ModelPath);

        if (frameScene is null
            || stackScene is null
            || motorScene is null
            || propScene is null
            || batteryScene is null
            || camVtxScene is null)
        {
            GD.PushWarning(
                $"ModularDroneAssembler: Missing component GLB(s) for build '{BuildKey(spec)}' " +
                $"(frame={frameScene is not null}, stack={stackScene is not null}, motor={motorScene is not null}, " +
                $"prop={propScene is not null}, battery={batteryScene is not null}, camVtx={camVtxScene is not null}).");
            return null;
        }

        var assembly = new Node3D
        {
            Name = "ModularDroneAssembly",
        };

        int count = 0;

        // 1. Frame at local origin (0, 0, 0)
        Node3D frameNode = InstantiateNode3D(frameScene, "Frame");
        frameNode.Position = Vector3.Zero;
        assembly.AddChild(frameNode);
        count++;

        // 2. FC + 4-in-1 ESC Stack flush on bottom plate (0, frame.StackMountY, 0)
        Node3D stackNode = InstantiateNode3D(stackScene, "FcEscStack");
        stackNode.Position = new Vector3(0f, frame.StackMountY, 0f);
        assembly.AddChild(stackNode);
        count++;

        // 3 & 4. 4 Brushless Motors + 4 Propellers snapped to exact frame motor pads.
        // All 4 Blender frames (including 7" Deadcat whose roots are offset) terminate their
        // 4 motor pads at exact Quad-X corners (±ArmLengthM * InvSqrt2, MotorMountY, ±ArmLengthM * InvSqrt2).
        float armXy = frame.ArmLengthM * InvSqrt2;
        float motorY = frame.MotorMountY;
        float propY = frame.MotorMountY + motor.PropSeatHeightM;

        for (int i = 0; i < 4; i++)
        {
            (float sx, float sz) = CornerSigns[i];
            float mx = sx * armXy;
            float mz = sz * armXy;

            Node3D motorNode = InstantiateNode3D(motorScene, MotorNodeNames[i]);
            motorNode.Position = new Vector3(mx, motorY, mz);
            assembly.AddChild(motorNode);
            count++;

            // Keep Prop_FL..RR with clean unit-scale orthonormal Basis so DroneRig.SpinPropellers
            // can spin each hub cleanly around local +Y without negative-scale basis distortion.
            var propPivot = new Node3D
            {
                Name = PropNodeNames[i],
                Position = new Vector3(mx, propY, mz),
                Basis = Basis.FromEuler(new Vector3(0f, InitialPropYawRad[i], 0f)),
            };

            Node3D propMeshNode = InstantiateNode3D(propScene, "PropMesh");
            propMeshNode.Position = Vector3.Zero;
            if (MotorModel.SpinSigns[i] < 0f)
            {
                // Mirror CW corners (FL, RR) on child mesh so CW/CCW blade pitch twist is physically accurate.
                propMeshNode.Scale = new Vector3(-1f, 1f, 1f);
            }

            propPivot.AddChild(propMeshNode);
            assembly.AddChild(propPivot);
            count++;
        }

        // 5. Battery flush on the frame's anti-slip foam pad (0, frame.BatteryMountY, batteryZ)
        float batteryZ = ResolveBatteryMountZ(frame, camVtx.HasActionCam);
        Node3D batteryNode = InstantiateNode3D(batteryScene, "Battery");
        batteryNode.Position = new Vector3(0f, frame.BatteryMountY, batteryZ);
        assembly.AddChild(batteryNode);
        count++;

        // 6. Camera & VTX Module — snap CameraAssembly, VtxAssembly, and optional ActionCamAssembly
        Node3D camVtxNode = InstantiateNode3D(camVtxScene, "CameraVtxModule");
        camVtxNode.Position = Vector3.Zero;
        assembly.AddChild(camVtxNode);
        SnapCameraVtxSubAssemblies(camVtxNode, frame);
        count++;

        componentCount = count;
        return assembly;
    }

    /// <summary>
    /// Clears the static <see cref="PackedScene"/> resource cache.
    /// </summary>
    public static void ClearCache()
    {
        SceneCache.Clear();
    }

    private static PackedScene? TryLoadPackedScene(string modelPath)
    {
        if (string.IsNullOrWhiteSpace(modelPath))
        {
            return null;
        }

        if (SceneCache.TryGetValue(modelPath, out PackedScene? cached)
            && cached is not null
            && GodotObject.IsInstanceValid(cached))
        {
            return cached;
        }

        if (!ResourceLoader.Exists(modelPath))
        {
            return null;
        }

        PackedScene? loaded = ResourceLoader.Load<PackedScene>(modelPath);
        if (loaded is not null)
        {
            SceneCache[modelPath] = loaded;
        }

        return loaded;
    }

    private static Node3D InstantiateNode3D(PackedScene scene, string nodeName)
    {
        Node raw = scene.Instantiate();
        if (raw is Node3D node3D)
        {
            node3D.Name = nodeName;
            return node3D;
        }

        var wrapper = new Node3D { Name = nodeName };
        wrapper.AddChild(raw);
        return wrapper;
    }

    /// <summary>
    /// Returns the exact Z center of each frame's top-deck anti-slip battery pad in
    /// <c>tools/blender/build_drone_components.py</c>, with a slight rear clearance bias
    /// on compact frames when a front top-mounted action camera is equipped.
    /// </summary>
    private static float ResolveBatteryMountZ(DroneFrameSpec frame, bool hasActionCam)
    {
        if (string.Equals(frame.Id, DroneComponentCatalog.FrameFreestyle5InId, StringComparison.OrdinalIgnoreCase))
        {
            return 0.014f;
        }

        if (string.Equals(frame.Id, DroneComponentCatalog.FrameRace5InId, StringComparison.OrdinalIgnoreCase))
        {
            return hasActionCam ? 0.012f : 0.006f;
        }

        if (string.Equals(frame.Id, DroneComponentCatalog.FrameCinewhoop35InId, StringComparison.OrdinalIgnoreCase))
        {
            return hasActionCam ? 0.014f : 0.010f;
        }

        if (string.Equals(frame.Id, DroneComponentCatalog.FrameLongRange7InId, StringComparison.OrdinalIgnoreCase))
        {
            return 0.010f;
        }

        return 0.010f;
    }

    /// <summary>
    /// Returns the top-front deck Z position for the 4K action camera TPU wedge so it sits
    /// cleanly on the carbon top plate ahead of the battery pack with zero overlap.
    /// </summary>
    private static float ResolveActionCamMountZ(DroneFrameSpec frame)
    {
        if (string.Equals(frame.Id, DroneComponentCatalog.FrameFreestyle5InId, StringComparison.OrdinalIgnoreCase))
        {
            return -0.042f;
        }

        if (string.Equals(frame.Id, DroneComponentCatalog.FrameRace5InId, StringComparison.OrdinalIgnoreCase))
        {
            return -0.036f;
        }

        if (string.Equals(frame.Id, DroneComponentCatalog.FrameCinewhoop35InId, StringComparison.OrdinalIgnoreCase))
        {
            return -0.034f;
        }

        if (string.Equals(frame.Id, DroneComponentCatalog.FrameLongRange7InId, StringComparison.OrdinalIgnoreCase))
        {
            return -0.062f;
        }

        return frame.CameraMountZ * 0.65f;
    }

    private static void SnapCameraVtxSubAssemblies(Node root, DroneFrameSpec frame)
    {
        if (root is Node3D node3D)
        {
            string name = node3D.Name.ToString();
            if (string.Equals(name, "CameraAssembly", StringComparison.Ordinal))
            {
                node3D.Position = new Vector3(0f, frame.CameraMountY, frame.CameraMountZ);
            }
            else if (string.Equals(name, "VtxAssembly", StringComparison.Ordinal))
            {
                node3D.Position = new Vector3(0f, frame.VtxMountY, frame.VtxMountZ);
            }
            else if (string.Equals(name, "ActionCamAssembly", StringComparison.Ordinal))
            {
                node3D.Position = new Vector3(0f, frame.BatteryMountY, ResolveActionCamMountZ(frame));
            }
        }

        foreach (Node child in root.GetChildren())
        {
            SnapCameraVtxSubAssemblies(child, frame);
        }
    }
}
