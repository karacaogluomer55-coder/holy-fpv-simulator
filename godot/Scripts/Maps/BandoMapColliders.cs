using Godot;

namespace HolyFpv.Godot.Maps;

/// <summary>
/// Generates exact triangle-mesh StaticBody3D colliders for all imported GLB obstacle meshes
/// under this node so every solid concrete wall, beam, column, silo, container shell, pipe wall,
/// and launchpad surface collides accurately while keeping every open bay, window, skylight,
/// container interior, and pipe bore 100% flyable.
/// </summary>
public partial class BandoMapColliders : Node3D
{
    public int GeneratedColliderCount { get; private set; }

    public override void _Ready()
    {
        EnsureCollidersGenerated();
    }

    public void EnsureCollidersGenerated()
    {
        if (GeneratedColliderCount > 0)
        {
            return;
        }

        GeneratedColliderCount = GenerateRecursive(this);
    }

    private static int GenerateRecursive(Node root)
    {
        int created = 0;

        foreach (Node child in root.GetChildren())
        {
            if (child is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
            {
                if (!HasExistingStaticBody(meshInstance))
                {
                    meshInstance.CreateTrimeshCollision();
                    ConfigureCreatedStaticBody(meshInstance);
                    created++;
                }
            }

            created += GenerateRecursive(child);
        }

        return created;
    }

    private static bool HasExistingStaticBody(Node node)
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is StaticBody3D)
            {
                return true;
            }
        }

        return false;
    }

    private static void ConfigureCreatedStaticBody(MeshInstance3D meshInstance)
    {
        foreach (Node child in meshInstance.GetChildren())
        {
            if (child is not StaticBody3D body)
            {
                continue;
            }

            body.CollisionLayer = 1;
            body.CollisionMask = 1;

            foreach (Node shapeNode in body.GetChildren())
            {
                if (shapeNode is CollisionShape3D { Shape: ConcavePolygonShape3D concave })
                {
                    concave.BackfaceCollision = true;
                }
            }
        }
    }
}
