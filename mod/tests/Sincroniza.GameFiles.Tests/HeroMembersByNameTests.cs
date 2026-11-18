using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Xunit;

namespace Sincroniza.GameFiles.Tests
{
    // The walk, the replay and the recorder reach the knight's controller by name; a name that is missing only
    // shows in the game, where the failure is silent apart from the log.
    public class HeroMembersByNameTests
    {
        private static string Managed => typeof(GameIndex).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "GameManaged").Value;

        private static TypeDefinition Hero(AssemblyDefinition assembly) =>
            assembly.MainModule.Types.Single(type => type.Name == "HeroController");

        [GameIndexTheory]
        [InlineData("move_input", "System.Single")]
        [InlineData("touchingWallL", "System.Boolean")]
        [InlineData("touchingWallR", "System.Boolean")]
        [InlineData("wallSlidingL", "System.Boolean")]
        [InlineData("wallSlidingR", "System.Boolean")]
        [InlineData("airDashed", "System.Boolean")]
        [InlineData("doubleJumped", "System.Boolean")]
        [InlineData("wallLocked", "System.Boolean")]
        [InlineData("wallJumpedL", "System.Boolean")]
        [InlineData("wallJumpedR", "System.Boolean")]
        [InlineData("wallLockSteps", "System.Int32")]
        [InlineData("WJLOCK_STEPS_SHORT", "System.Int32")]
        [InlineData("wallslideDustPrefab", "UnityEngine.ParticleSystem")]
        public void Every_field_read_by_name_exists_with_its_type(string name, string type)
        {
            using (var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(Managed, "Assembly-CSharp.dll")))
            {
                var field = Hero(assembly).Fields.SingleOrDefault(entry => entry.Name == name);
                Assert.NotNull(field);
                Assert.False(field.IsStatic);
                Assert.Equal(type, field.FieldType.FullName);
            }
        }

        [GameIndexTheory]
        [InlineData("CanJump")]
        [InlineData("HeroJump")]
        [InlineData("JumpReleased")]
        [InlineData("CanDash")]
        [InlineData("HeroDash")]
        [InlineData("CanDoubleJump")]
        [InlineData("DoDoubleJump")]
        [InlineData("CanWallJump")]
        [InlineData("DoWallJump")]
        [InlineData("Move")]
        [InlineData("LookForInput")]
        [InlineData("CanWallSlide")]
        [InlineData("CancelFallEffects")]
        [InlineData("CancelWallsliding")]
        public void Every_method_called_by_name_exists_on_the_instance(string name)
        {
            using (var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(Managed, "Assembly-CSharp.dll")))
            {
                Assert.Contains(Hero(assembly).Methods, method => method.Name == name && !method.IsStatic);
            }
        }
    }
}
