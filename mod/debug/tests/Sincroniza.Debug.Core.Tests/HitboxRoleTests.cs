using Sincroniza.Debug.Core.Hitboxes;
using Xunit;

namespace Sincroniza.Debug.Core.Tests;

public class HitboxRoleTests
{
    [Fact]
    public void SceneHostRunningTheOriginalDrawsItAsHost() =>
        Assert.Equal(HitboxRole.HostEntity, HitboxRoles.ForEntity(runsReplica: false, originalActive: true, replicaActive: false));

    [Fact]
    public void GuestRunningTheReplicaDrawsItAsReplica() =>
        Assert.Equal(HitboxRole.Replica, HitboxRoles.ForEntity(runsReplica: true, originalActive: false, replicaActive: true));

    [Fact]
    public void ReplicaShownWhileRunningTheOriginalIsBroken() =>
        Assert.Equal(HitboxRole.Broken, HitboxRoles.ForEntity(runsReplica: false, originalActive: false, replicaActive: true));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BothBodiesShownIsBroken(bool runsReplica) =>
        Assert.Equal(HitboxRole.Broken, HitboxRoles.ForEntity(runsReplica, originalActive: true, replicaActive: true));

    [Fact]
    public void HiddenEntityKeepsTheRoleOfWhoRunsIt() =>
        Assert.Equal(HitboxRole.Replica, HitboxRoles.ForEntity(runsReplica: true, originalActive: false, replicaActive: false));

    [Fact]
    public void HostChangeSwapsTheRoleOfTheSameEntity()
    {
        HitboxRole before = HitboxRoles.ForEntity(runsReplica: true, originalActive: false, replicaActive: true);
        HitboxRole after = HitboxRoles.ForEntity(runsReplica: false, originalActive: true, replicaActive: false);
        Assert.Equal(HitboxRole.Replica, before);
        Assert.Equal(HitboxRole.HostEntity, after);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EntityWithoutReplicaIsSharedEvenWithBothBodiesShown(bool runsReplica) =>
        Assert.Equal(HitboxRole.Shared, HitboxRoles.ForEntity(runsReplica, originalActive: true, replicaActive: true, hasReplica: false));

    [Theory]
    [InlineData(true, HitboxRole.HostKnight)]
    [InlineData(false, HitboxRole.GuestKnight)]
    public void LocalKnightFollowsTheSceneHost(bool sceneHost, HitboxRole expected) =>
        Assert.Equal(expected, HitboxRoles.ForLocalKnight(sceneHost));
}
