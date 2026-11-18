using Sincroniza.Core.Bosses.Retreat;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses.Retreat
{
    public class RetreatPathTests
    {
        [Fact]
        public void A_way_out_that_goes_on_into_the_next_room_ends_at_its_last_point_in_this_one()
        {
            var path = new List<RetreatPoint> {
                new RetreatPoint { X = 30f, Y = 6f }, new RetreatPoint { X = 7f, Y = 6f },
                new RetreatPoint { X = 122f, Y = 24f }, new RetreatPoint { X = 20f, Y = 6f },
            };
            var kept = RetreatPath.InRoom(path, 40f, 30f);
            Assert.Equal(2, kept.Count);
            Assert.Equal(7f, kept[1].X);
            Assert.Empty(RetreatPath.InRoom(new List<RetreatPoint> { new RetreatPoint { X = -1f, Y = 0f } }, 40f, 30f));
        }

        // A floor at height 0 from x 0 to 10, then a platform at height 5 above x 4 to 6.
        private static readonly List<RetreatPoint> Path = new List<RetreatPoint> {
            new RetreatPoint { X = 0f, Y = 0f, Grounded = true },
            new RetreatPoint { X = 3f, Y = 0f, Grounded = true },
            new RetreatPoint { X = 5f, Y = 5f, Grounded = true },
            new RetreatPoint { X = 8f, Y = 0f, Grounded = true },
            new RetreatPoint { X = 9f, Y = 2f, Grounded = false },
        };

        [Fact]
        public void A_knight_joins_on_its_own_floor_even_when_a_platform_above_is_nearer()
        {
            // At x 5 on the floor, the platform point straight above is 5 away, the floor point at x 3 only 2.
            Assert.Equal(1, RetreatPath.Start(Path, 5f, 0f));
            Assert.Equal(1, RetreatPath.Start(Path, 4.6f, 0.5f));
        }

        [Fact]
        public void A_knight_on_the_platform_joins_there() => Assert.Equal(2, RetreatPath.Start(Path, 5.5f, 5f));

        [Fact]
        public void A_point_in_the_air_is_never_where_a_walk_begins() => Assert.Equal(3, RetreatPath.Start(Path, 9f, 2f));

        [Fact]
        public void A_knight_off_every_floor_still_joins_the_nearest_ground() => Assert.Equal(2, RetreatPath.Start(Path, 5f, 20f));

        [Fact]
        public void An_empty_path_has_no_start() => Assert.Equal(-1, RetreatPath.Start(new List<RetreatPoint>(), 0f, 0f));

        private static RetreatSample At(float x, float y, bool grounded = true) =>
            new RetreatSample { X = x, Y = y, Grounded = grounded, FacingRight = true };

        [Fact]
        public void A_recording_keeps_a_point_every_fifth_of_a_unit_and_where_a_jump_begins_and_is_let_go()
        {
            var recording = new RetreatRecording();
            for (var i = 0; i <= 100; i++) recording.Sample(At(i * 0.02f, 0f));
            var xs = recording.Points.Select(p => p.X).ToArray();
            Assert.InRange(xs.Length, 10, 11);
            Assert.All(xs.Zip(xs.Skip(1), (a, b) => b - a), gap => Assert.InRange(gap, 0.19f, 0.23f));

            var jumping = At(2.05f, 0f);
            jumping.Jumping = true;
            recording.Sample(jumping);
            jumping = At(2.1f, 0.3f, false);
            jumping.Jumping = true;
            recording.Sample(jumping);
            recording.Sample(At(2.15f, 0.6f, false));
            var jump = recording.Points.Single(p => p.Jump);
            var release = recording.Points.Single(p => p.Release);
            Assert.True(jump.Grounded);
            Assert.Equal(2.05f, jump.X);
            Assert.False(release.Grounded);
            Assert.Equal(2.15f, release.X);
        }

        [Fact]
        public void A_recording_keeps_thirty_points_a_second_while_the_knight_moves_slowly()
        {
            var recording = new RetreatRecording();
            for (var frame = 0; frame <= 60; frame++)
            {
                var sample = At(frame * 0.06f, 3f, false);
                sample.Time = frame / 60f;
                recording.Sample(sample);
            }
            Assert.Equal(31, recording.Points.Count);

            var still = new RetreatRecording();
            for (var frame = 0; frame <= 60; frame++)
            {
                var sample = At(frame % 2 * 0.001f, 0f);
                sample.Time = frame / 60f;
                still.Sample(sample);
            }
            Assert.Single(still.Points);
        }

        [Fact]
        public void A_knight_in_the_air_is_left_to_the_game_near_the_way_and_put_back_when_it_strays()
        {
            var path = new List<RetreatPoint> {
                new RetreatPoint { X = 0f, Y = 0f, Grounded = true }, new RetreatPoint { X = 1f, Y = 1f },
                new RetreatPoint { X = 2f, Y = 2f }, new RetreatPoint { X = 3f, Y = 2f, Grounded = true },
            };
            Assert.Equal((1.2f, 1f), RetreatPath.Kept(path, 1, 1.2f, 1f));
            var kept = RetreatPath.Kept(path, 1, 1f, -1f);
            Assert.InRange(System.Math.Sqrt((kept.X - 0f) * (kept.X - 0f) + (kept.Y - 0f) * (kept.Y - 0f)), 0.39, 0.41);
            Assert.True(kept.Y > -1f);
            var below = RetreatPath.Kept(path, 3, 2.5f, 0f);
            Assert.Equal(2.5f, below.X, 3);
            Assert.Equal(2f - RetreatPath.Drift, below.Y, 3);
        }

        [Fact]
        public void A_recording_keeps_where_each_ability_begins_and_the_way_the_knight_faced()
        {
            var recording = new RetreatRecording();
            recording.Sample(At(0f, 0f));
            var dash = At(0.1f, 0f);
            dash.FacingRight = false;
            dash.Dashing = true;
            recording.Sample(dash);
            dash.X = 0.2f;
            recording.Sample(dash);
            Assert.Equal("dash", recording.LastAction);
            var air = At(0.3f, 2f, false);
            air.DoubleJumping = true;
            recording.Sample(air);
            Assert.Equal("double jump", recording.LastAction);
            air = At(0.35f, 2.1f, false);
            air.WallJumping = true;
            recording.Sample(air);

            var started = recording.Points.Single(p => p.Dash);
            Assert.False(started.FacingRight);
            Assert.Equal(0.1f, started.X);
            Assert.Single(recording.Points, p => p.DoubleJump);
            Assert.Single(recording.Points, p => p.WallJump);
            Assert.Equal("wall jump", recording.LastAction);
            Assert.False(started.FromWall);
        }

        [Fact]
        public void Along_a_jump_the_replay_heads_past_the_points_straight_above_instead_of_stopping_in_the_air()
        {
            // A jump to the right: the points climb almost straight up before they advance.
            var path = new List<RetreatPoint> {
                new RetreatPoint { X = 0f, Y = 0f }, new RetreatPoint { X = 0.1f, Y = 0.5f }, new RetreatPoint { X = 0.2f, Y = 1f },
                new RetreatPoint { X = 0.3f, Y = 1.5f }, new RetreatPoint { X = 0.9f, Y = 1.8f }, new RetreatPoint { X = 1.5f, Y = 1.8f },
            };
            Assert.Equal(0.9f, RetreatPath.Heading(path, 1, 0.1f, 0.4f));
        }

        [Fact]
        public void In_the_air_the_replay_holds_the_direction_the_player_held_even_past_a_point_left_behind()
        {
            // The knight at 0.9 has gone past the point at 0.3 it has not yet counted as passed; aimed at points it
            // would turn back, but the player held right throughout.
            var path = new List<RetreatPoint> {
                new RetreatPoint { X = 0f, Y = 0f, Input = 1f }, new RetreatPoint { X = 0.3f, Y = 1.5f, Input = 1f },
                new RetreatPoint { X = 1.5f, Y = 1.8f, Input = 1f },
            };
            Assert.True(RetreatPath.Target(path, 1, 0.9f, false, 0.4f) > 0.9f + 0.4f);
            path[0].Input = 0f;
            Assert.Equal(0.9f, RetreatPath.Target(path, 1, 0.9f, false, 0.4f));
        }

        [Fact]
        public void On_the_ground_or_without_the_direction_held_the_replay_heads_along_the_points()
        {
            var path = new List<RetreatPoint> {
                new RetreatPoint { X = 0f, Y = 0f }, new RetreatPoint { X = 1f, Y = 0f }, new RetreatPoint { X = 2f, Y = 0f },
            };
            Assert.Equal(1f, RetreatPath.Target(path, 1, 0.2f, false, 0.4f));
            path[0].Input = -1f;
            Assert.Equal(1f, RetreatPath.Target(path, 1, 0.2f, true, 0.4f));
        }

        [Fact]
        public void A_point_left_behind_is_never_aimed_at_again()
        {
            // The jump was recorded at 21.77 in the air; the knight walked under it to 22.19.
            var path = new List<RetreatPoint> {
                new RetreatPoint { X = 21.77f, Y = 201.92f, Jump = true }, new RetreatPoint { X = 22.03f, Y = 202.42f },
                new RetreatPoint { X = 22.32f, Y = 202.96f }, new RetreatPoint { X = 22.87f, Y = 204f },
            };
            Assert.Equal(22.87f, RetreatPath.Heading(path, 0, 22.19f, 0.4f));
        }

        [Fact]
        public void A_jump_against_a_wall_is_aimed_at_even_though_the_path_turns_back_after_it()
        {
            // Walking right to the wall at 39.73, jumping up it and wall jumping back to the left.
            var path = new List<RetreatPoint> {
                new RetreatPoint { X = 39.09f, Y = 201.41f, Grounded = true }, new RetreatPoint { X = 39.63f, Y = 201.41f, Grounded = true },
                new RetreatPoint { X = 39.73f, Y = 201.63f, Jump = true }, new RetreatPoint { X = 39.73f, Y = 204f },
                new RetreatPoint { X = 39.25f, Y = 206.2f, WallJump = true }, new RetreatPoint { X = 38.3f, Y = 207.3f },
            };
            Assert.Equal(39.73f, RetreatPath.Heading(path, 2, 39.09f, 0.4f));
        }

        [Fact]
        public void A_jump_takes_off_where_the_knight_left_the_floor_whatever_its_height()
        {
            var path = new List<RetreatPoint> {
                new RetreatPoint { X = 22.6f, Y = 201.93f, Jump = true }, new RetreatPoint { X = 22.88f, Y = 202.45f },
            };
            Assert.False(RetreatPath.TookOff(path, 0, 22.4f));
            Assert.True(RetreatPath.TookOff(path, 0, 22.6f));
            // The same place along the floor does not count as passed by height and distance alone.
            Assert.False(RetreatPath.Passed(path, 0, 22.6f, 201.41f));
        }

        [Fact]
        public void A_knight_that_climbed_onto_the_ledge_sooner_rejoins_the_path_on_the_ledge()
        {
            var path = new List<RetreatPoint> {
                new RetreatPoint { X = 0.5f, Y = 201.41f, Grounded = true },
                new RetreatPoint { X = 0.6f, Y = 209f, WallJump = true },
                new RetreatPoint { X = 0.6f, Y = 212.3f, WallJump = true },
                new RetreatPoint { X = -2.4f, Y = 213.41f, Grounded = true },
                new RetreatPoint { X = -8.2f, Y = 213.41f, Grounded = true },
            };
            Assert.Equal(3, RetreatPath.Landed(path, 2, 213.41f));
            // Still at the foot of the wall, the climb goes on.
            Assert.Equal(-1, RetreatPath.Landed(path, 2, 201.41f));
        }

        [Fact]
        public void A_knight_before_a_jump_over_a_gap_is_not_taken_past_it()
        {
            var path = new List<RetreatPoint> {
                new RetreatPoint { X = 0f, Y = 10f, Grounded = true },
                new RetreatPoint { X = 1f, Y = 11f, Jump = true },
                new RetreatPoint { X = 4f, Y = 10f, Grounded = true },
            };
            Assert.Equal(-1, RetreatPath.Landed(path, 1, 10f));
        }

        [Fact]
        public void A_jump_begun_while_clinging_is_kept_as_a_wall_jump()
        {
            var recording = new RetreatRecording();
            recording.Sample(new RetreatSample { X = 39.7f, Y = 205f, WallSliding = true });
            recording.Sample(new RetreatSample { X = 39.5f, Y = 205.3f, Jumping = true });
            Assert.True(recording.Points.Single(p => p.Jump).WallJump);
        }

        [Fact]
        public void A_jump_keeps_how_long_it_was_held()
        {
            var recording = new RetreatRecording();
            recording.Sample(new RetreatSample { X = 0f, Grounded = true, Time = 1f });
            recording.Sample(new RetreatSample { X = 0.2f, Y = 0.5f, Jumping = true, JumpHeld = true, Time = 1.02f });
            recording.Sample(new RetreatSample { X = 0.4f, Y = 0.9f, JumpHeld = true, Time = 1.1f });
            recording.Sample(new RetreatSample { X = 0.6f, Y = 1.1f, Time = 1.14f });
            var jump = recording.Points.Single(p => p.Jump);
            Assert.Equal(0.12f, jump.Hold.Value, 3);
        }

        [Fact]
        public void A_change_of_direction_is_kept_where_it_happened()
        {
            var recording = new RetreatRecording();
            var right = At(0f, 0f);
            right.Input = 1f;
            recording.Sample(right);
            var left = At(0.1f, 0f);
            left.Input = -1f;
            recording.Sample(left);
            Assert.Equal(2, recording.Points.Count);
            Assert.Equal(-1f, recording.Points[1].Input);
        }

        [Fact]
        public void A_way_out_straight_up_keeps_the_knight_where_it_is()
        {
            var path = new List<RetreatPoint> {
                new RetreatPoint { X = 0f, Y = 0f }, new RetreatPoint { X = 0.05f, Y = 1f }, new RetreatPoint { X = 0f, Y = 2f },
            };
            Assert.Equal(0f, RetreatPath.Heading(path, 0, 0f, 0.4f));
        }

        [Fact]
        public void A_dash_begun_on_a_wall_is_kept_as_one_even_though_the_slide_ends_as_it_begins()
        {
            var recording = new RetreatRecording();
            var slide = At(0f, 3f, false);
            slide.WallSliding = true;
            recording.Sample(slide);
            var dash = At(0.1f, 3f, false);
            dash.Dashing = true;
            recording.Sample(dash);
            Assert.True(recording.Points.Single(p => p.Dash).FromWall);
        }

        [Fact]
        public void A_knight_carried_past_points_by_a_dash_does_not_turn_back_for_them()
        {
            // Points along x 0 to 3; the knight is already at 2.6 while the replay looks at the point at 1.
            var line = new List<RetreatPoint> {
                new RetreatPoint { X = 0f, Grounded = true }, new RetreatPoint { X = 1f, Grounded = true },
                new RetreatPoint { X = 2f, Grounded = true }, new RetreatPoint { X = 3f, Grounded = true },
            };
            Assert.True(RetreatPath.Passed(line, 1, 2.6f, 0f));
            Assert.False(RetreatPath.Passed(line, 2, 1.2f, 0f));
            Assert.False(RetreatPath.Passed(line, 3, 2f, 0f));
            Assert.True(RetreatPath.Passed(line, 3, 2.8f, 0f));
        }

        [Fact]
        public void A_point_above_is_passed_only_once_the_knight_has_risen_to_it()
        {
            var climb = new List<RetreatPoint> {
                new RetreatPoint { X = 0f, Y = 0f, Grounded = true, Jump = true },
                new RetreatPoint { X = 0f, Y = 2f }, new RetreatPoint { X = 0f, Y = 4f },
            };
            Assert.False(RetreatPath.Passed(climb, 1, 0f, 0.5f));
            Assert.True(RetreatPath.Passed(climb, 1, 0f, 2.2f));
        }

        [Fact]
        public void The_place_where_the_recording_stops_is_its_last_point()
        {
            var recording = new RetreatRecording();
            recording.Sample(At(0f, 0f));
            recording.Sample(At(0.2f, 0f));
            recording.Finish(0.2f, 0f, true);
            Assert.Equal(0.2f, recording.Points.Last().X);
            Assert.Equal(2, recording.Points.Count);
            recording.Finish(0.2f, 0f, true);
            Assert.Equal(2, recording.Points.Count);
        }
    }
}
