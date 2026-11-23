using System.Reflection;
using Xunit;

namespace Sincroniza.Core.Tests.HkmpPayloads;

// Players connect through tunnels that stall for a few seconds; the shipped HKMP must ride those stalls out. Its
// deadlines live in one table, whose values and relations HKMP's own tests check; here the payload must carry it.
public class ConnectionToleranceTests
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Theory]
    [InlineData("Silence")]
    [InlineData("Drop")]
    [InlineData("ClientHandshake")]
    [InlineData("GiveUp")]
    public void The_shipped_hkmp_takes_its_deadlines_from_one_table(string deadline)
    {
        System.Type table = HkmpPayload.Assembly.GetType("Hkmp.Networking.Timing.ConnectionTimeouts", true);
        Assert.NotNull(table.GetProperty(deadline, Instance));
    }
}
