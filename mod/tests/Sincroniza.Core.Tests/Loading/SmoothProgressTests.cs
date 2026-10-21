using Sincroniza.Core.Loading;
using Xunit;

namespace Sincroniza.Core.Tests.Loading {
    public class SmoothProgressTests {
        [Fact]
        public void It_starts_empty() {
            Assert.Equal(0f, new SmoothProgress().Shown);
        }

        [Fact]
        public void It_moves_towards_the_target_without_passing_it() {
            var progress = new SmoothProgress();
            progress.Advance(0.5f, 0.016f);
            Assert.InRange(progress.Shown, 0.01f, 0.5f);
        }

        [Fact]
        public void It_reaches_the_target_given_enough_time() {
            var progress = new SmoothProgress();
            for (var i = 0; i < 120; i++) {
                progress.Advance(0.8f, 0.016f);
            }

            Assert.Equal(0.8f, progress.Shown, 3);
        }

        [Fact]
        public void It_never_goes_back() {
            var progress = new SmoothProgress();
            progress.Advance(0.6f, 1f);
            var before = progress.Shown;
            progress.Advance(0.2f, 1f);
            Assert.Equal(before, progress.Shown);
        }

        [Fact]
        public void Targets_outside_the_range_are_clamped() {
            var progress = new SmoothProgress();
            progress.Advance(3f, 10f);
            Assert.Equal(1f, progress.Shown, 3);
        }
    }
}
