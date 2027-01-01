using System.Numerics;
using HolyFpv.Core;
using Xunit;

namespace HolyFpv.Core.Tests;

public sealed class SmokeTests
{
    [Fact]
    public void CoreInfo_ExposesExpectedIdentityAndPhysicsRate()
    {
        Assert.Equal("HOLY FPV", CoreInfo.ProductName);
        Assert.Equal(480, CoreInfo.PhysicsSubstepHz);
        Assert.False(string.IsNullOrWhiteSpace(CoreInfo.Version));
    }

    [Fact]
    public void CoreAssembly_DoesNotReferenceGodotSharp()
    {
        var referencedAssemblies = typeof(CoreInfo).Assembly.GetReferencedAssemblies();
        Assert.DoesNotContain(
            referencedAssemblies,
            a => a.Name is not null && a.Name.Contains("Godot", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void SystemNumerics_Vector3WorksInPureCore()
    {
        var forward = -Vector3.UnitZ;
        Assert.Equal(1f, forward.Length(), precision: 5);
    }
}
