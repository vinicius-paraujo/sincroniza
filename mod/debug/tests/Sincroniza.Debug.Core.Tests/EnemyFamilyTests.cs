using Sincroniza.Debug.Core.Survey;
using Xunit;

namespace Sincroniza.Debug.Core.Tests;

// Each case is an enemy of the game files: its components come from the survey of every scene.
public class EnemyFamilyTests
{
    [Fact]
    public void BuzzerAimsThroughItsMachineVariable() =>
        Assert.Equal(EnemyFamily.MachineVariable, EnemyFamilies.Classify(new EnemyTraits
        {
            Name = "Buzzer 1",
            Registered = true,
            AimsByVariable = true,
            Components = new[] { "EnemyKillEventListener", "EventRegister", "LineOfSightDetector" },
        }));

    [Fact]
    public void ZombieFungusWithAnAlertRangeChildIsOfTheAlertRangeFamily() =>
        Assert.Equal(EnemyFamily.AlertRange, EnemyFamilies.Classify(new EnemyTraits
        {
            Name = "Zombie Fungus A",
            Registered = true,
            HasAlertRange = true,
            Components = new[] { "LineOfSightDetector", "PersistentBoolItem", "Walker" },
        }));

    [Fact]
    public void FatFlukeAimsThroughItsWalker()
    {
        var traits = new EnemyTraits { Name = "Fat Fluke", Registered = true, Components = new[] { "PersistentBoolItem", "Walker" } };
        Assert.Equal(EnemyFamily.Component, EnemyFamilies.Classify(traits));
        Assert.Equal(new[] { "Walker" }, EnemyFamilies.KnightReadingComponentsOf(traits));
    }

    [Fact]
    public void GraveZombieOutsideTheRegistryIsUnregisteredWhateverItAimsAt() =>
        Assert.Equal(EnemyFamily.Unregistered, EnemyFamilies.Classify(new EnemyTraits
        {
            Name = "Grave Zombie",
            Registered = false,
            AimsByVariable = true,
        }));

    [Fact]
    public void BuzzerMadeDuringPlayIsJudgedByItsAim() =>
        Assert.Equal(EnemyFamily.MachineVariable, EnemyFamilies.Classify(new EnemyTraits
        {
            Name = "Buzzer(Clone)",
            Registered = true,
            AimsByVariable = true,
        }));

    [Fact]
    public void ObjectMadeDuringPlayWithoutAimIsSpawned() =>
        Assert.Equal(EnemyFamily.Spawned, EnemyFamilies.Classify(new EnemyTraits
        {
            Name = "Lil Jellyfish(Clone)",
            Registered = true,
        }));

    [Fact]
    public void CrawlerOnlyPatrols() =>
        Assert.Equal(EnemyFamily.PatrolOnly, EnemyFamilies.Classify(new EnemyTraits
        {
            Name = "Crawler 2",
            Registered = true,
            Components = new[] { "DamageHero", "PlayMakerCollisionEnter2D", "PlayMakerCollisionStay2D" },
        }));

    [Theory]
    [InlineData("Abyss Crawler (1)(Clone)", "Abyss Crawler (1)")]
    [InlineData("Hatcher Baby(Clone)(Clone)", "Hatcher Baby(Clone)")]
    [InlineData("Abyss Crawler (1)", "Abyss Crawler (1)")]
    public void ReplicaOfADestroyedOriginalIsNamedAfterTheOriginal(string replica, string original) =>
        Assert.Equal(original, EnemyFamilies.WithoutCloneSuffix(replica));

    [Theory]
    [InlineData("Buzzer", "Buzzer")]
    [InlineData("Buzzer 2", "Buzzer")]
    [InlineData("Moss Charger (2)", "Moss Charger")]
    [InlineData("Moss Charger 1 (2)", "Moss Charger")]
    [InlineData("Hatcher Baby(Clone)", "Hatcher Baby")]
    [InlineData("fluke_baby_02", "fluke_baby_02")]
    public void KindDropsTheRoomNumberingAndTheCloneSuffix(string name, string kind) =>
        Assert.Equal(kind, EnemyKinds.KindOf(name));
}
