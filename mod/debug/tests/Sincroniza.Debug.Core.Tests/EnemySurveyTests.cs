using System.Collections.Generic;
using System.Linq;
using Sincroniza.Debug.Core.Survey;
using Xunit;

namespace Sincroniza.Debug.Core.Tests;

public class EnemySurveyTests
{
    private static EnemySample Sample(long ms, float x, int id = 3, float scaleX = 1f, int copies = 1) =>
        new EnemySample { Ms = ms, Id = id, Name = "Climber 1", X = x, Y = 11f, ScaleX = scaleX, ScaleY = 1f, ActiveCopies = copies };

    private static EnemySurvey Survey(params EnemySample[] samples) => new EnemySurvey { Samples = samples.ToList() };

    [Theory]
    [InlineData("Climber 1", true)]
    [InlineData("Climber 1(Clone)", true)]
    [InlineData("Moss Charger 1 (2)", true)]
    [InlineData("Mage", true)]
    [InlineData("Mage Blob 1", false)]
    [InlineData("Climber Spawner", false)]
    public void Kinds_match_the_names_a_room_gives_its_copies(string name, bool expected)
    {
        Assert.Equal(expected, new EnemyKinds(new[] { "Climber", "Moss Charger", "Mage" }).Matches(name));
    }

    [Fact]
    public void A_climber_going_round_a_platform_names_its_corners()
    {
        var motion = new MotionStates();
        var seen = new HashSet<string>();
        float[] rotations = { 0f, 45f, 90f, 180f, 270f };
        for (int i = 0; i < rotations.Length; i++)
        {
            seen.UnionWith(motion.Observe(new BodyFrame { Id = 1, Time = i * 0.5, X = i * 2f, RotationZ = rotations[i], ScaleX = 1f }));
        }

        Assert.Contains("Body=Rot0", seen);
        Assert.Contains("Body=Rot90", seen);
        Assert.Contains("Body=Rot270", seen);
        Assert.Contains("Body=Moving", seen);
    }

    [Fact]
    public void A_crawler_flipping_its_scale_turns_and_a_centipede_burrows()
    {
        var motion = new MotionStates();
        var seen = new HashSet<string>();
        seen.UnionWith(motion.Observe(new BodyFrame { Id = 1, Time = 0, ScaleX = 1f, Drawn = true }));
        seen.UnionWith(motion.Observe(new BodyFrame { Id = 1, Time = 0.1, ScaleX = -1f, Drawn = false }));

        Assert.Contains("Body=Turn", seen);
        Assert.Contains("Body=Hidden", seen);
    }

    [Fact]
    public void A_still_body_is_not_moving()
    {
        var motion = new MotionStates();
        var seen = new HashSet<string>();
        for (int i = 0; i < 30; i++) seen.UnionWith(motion.Observe(new BodyFrame { Id = 1, Time = i * 0.1, X = 5f, ScaleX = 1f }));

        Assert.DoesNotContain("Body=Moving", seen);
        Assert.DoesNotContain("Body=Turn", seen);
    }

    [Fact]
    public void A_replica_shown_beside_a_running_original_is_reported()
    {
        var found = SurveyJudge.Copies(Survey(Sample(0, 1f), Sample(100, 1f, copies: 2)), "gog").ToList();

        Assert.Single(found);
        Assert.Contains("entity 3", found[0]);
    }

    [Fact]
    public void A_replica_that_lags_behind_still_matches_its_original()
    {
        EnemySurvey host = Survey(Enumerable.Range(0, 20).Select(i => Sample(i * 100, i * 0.2f)).ToArray());
        EnemySurvey replica = Survey(Enumerable.Range(0, 20).Select(i => Sample(i * 100 + 30, (i - 1) * 0.2f)).ToArray());

        Assert.Empty(SurveyJudge.Bodies(host, replica, 1f));
    }

    [Fact]
    public void A_body_left_elsewhere_on_one_copy_is_reported()
    {
        EnemySurvey host = Survey(Enumerable.Range(0, 20).Select(i => Sample(i * 100, 10f)).ToArray());
        EnemySurvey replica = Survey(Enumerable.Range(0, 20).Select(i => Sample(i * 100, 14f, scaleX: -1f)).ToArray());

        var found = SurveyJudge.Bodies(host, replica, 1f).ToList();

        Assert.Contains(found, text => text.Contains("apart"));
        Assert.Contains(found, text => text.Contains("scale"));
    }

    [Fact]
    public void A_part_left_behind_by_a_former_host_is_one_too_many()
    {
        var host = new List<PartSighting> { new PartSighting { Name = "Cover", X = 13.4f, Y = 36f } };
        var former = new List<PartSighting>
        {
            new PartSighting { Name = "Cover", X = 13.4f, Y = 36f },
            new PartSighting { Name = "Cover", X = 13.4f, Y = 36f },
        };

        Assert.Single(PartMatcher.Differences(former, host, new[] { "Cover" }, 1f, "on the other copy"));
        Assert.Empty(PartMatcher.Differences(host, host, new[] { "Cover" }, 1f, "on the other copy"));
    }

    [Fact]
    public void A_part_placed_away_from_the_control_is_reported()
    {
        var control = new List<PartSighting> { new PartSighting { Name = "Roam Range", X = 25.7f, Y = 64.1f } };
        var moved = new List<PartSighting> { new PartSighting { Name = "Roam Range", X = 40f, Y = 50f } };

        Assert.Single(PartMatcher.Differences(moved, control, new[] { "Roam Range" }, 1f, "in the control"));
    }

    [Fact]
    public void A_requirement_is_met_by_either_copy()
    {
        var gog = new EnemySurvey { States = new HashSet<string> { "Body=Turn" } };
        var steam = new EnemySurvey { States = new HashSet<string> { "Mage=Teleport" } };

        Assert.Empty(SurveyJudge.Required(new[] { "Body=Turn", "Mage=Teleport|Mage=Tele Line" }, new[] { gog, steam }));
        Assert.Single(SurveyJudge.Required(new[] { "Body=Hidden" }, new[] { gog, steam }));
    }

    [Fact]
    public void The_scene_host_must_run_the_entities_the_control_left_active()
    {
        var control = new EnemySurvey { ActiveEntities = new List<int> { 1, 2 } };
        var host = new EnemySurvey { ActiveEntities = new List<int> { 1 } };

        Assert.Single(SurveyJudge.ActiveEntities(host, control));
    }
}
