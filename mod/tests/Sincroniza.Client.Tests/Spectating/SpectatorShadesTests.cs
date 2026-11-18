using System;
using Sincroniza.Client.Spectating;
using UnityEngine;
using Xunit;
using Sincroniza.Core.Spectating;

namespace Sincroniza.Client.Tests.Spectating
{
    public class SpectatorShadesTests
    {
        [Fact]
        public void Every_phase_restores_on_fight_end_and_only_spectator_related_phases_hide()
        {
            foreach (SpectatorPhase phase in Enum.GetValues(typeof(SpectatorPhase)))
            {
                Assert.False(SpectatorShades.ShouldHide(false, phase, false));
                Assert.False(SpectatorShades.ShouldHide(false, phase, true));
                Assert.Equal(phase == SpectatorPhase.Dying || phase == SpectatorPhase.Returning
                    || phase == SpectatorPhase.Watching, SpectatorShades.ShouldHide(true, phase, false));
            }
            Assert.True(SpectatorShades.ShouldHide(true, SpectatorPhase.None, true));
            Assert.False(SpectatorShades.ShouldHide(true, SpectatorPhase.None, false));
        }

        [Fact]
        public void Hiding_preserves_native_renderer_enablement_and_restores_only_its_override()
        {
            var shade = new GameObject("Hollow Shade");
            var body = new Renderer(); var particles = new Renderer { enabled = false };
            shade.Renderers.Add(body); shade.Renderers.Add(particles);
            var visibility = new SpectatorShades();
            visibility.Apply(new[] { shade }, true);
            Assert.True(body.forceRenderingOff); Assert.True(particles.forceRenderingOff);
            Assert.True(body.enabled); Assert.False(particles.enabled); Assert.True(shade.activeInHierarchy);
            // Native animation changes remain in force after spectator exit.
            body.enabled = false; particles.enabled = true;
            visibility.Restore();
            Assert.False(body.forceRenderingOff); Assert.False(particles.forceRenderingOff);
            Assert.False(body.enabled); Assert.True(particles.enabled);
        }

        [Fact]
        public void Repeated_frames_and_new_effects_restore_the_original_values()
        {
            var shade = new GameObject("Hollow Shade(Clone)");
            var body = new Renderer(); var alreadyHidden = new Renderer { forceRenderingOff = true };
            shade.Renderers.Add(body); shade.Renderers.Add(alreadyHidden);
            var visibility = new SpectatorShades();
            visibility.Apply(new[] { shade }, true);
            var effect = new Renderer(); shade.Renderers.Add(effect);
            visibility.Apply(new[] { shade }, true);
            visibility.Apply(Array.Empty<GameObject>(), false);
            Assert.False(body.forceRenderingOff); Assert.False(effect.forceRenderingOff); Assert.True(alreadyHidden.forceRenderingOff);
            visibility.Restore();
            Assert.False(body.forceRenderingOff);
        }

        [Fact]
        public void A_new_session_cannot_reuse_an_old_suppression_snapshot()
        {
            var shade = new GameObject("Hollow Shade"); var body = new Renderer(); shade.Renderers.Add(body);
            var visibility = new SpectatorShades();
            visibility.Apply(new[] { shade }, true); visibility.Restore();
            body.forceRenderingOff = true;
            visibility.Apply(new[] { shade }, true); visibility.Restore();
            Assert.True(body.forceRenderingOff);
        }

        [Theory]
        [InlineData("Hollow Shade", true)]
        [InlineData("Hollow Shade(Clone)", true)]
        [InlineData("Shade Sibling", false)]
        [InlineData("Hollow Shade Death", false)]
        [InlineData("Hollow Shade Depart", false)]
        public void Only_the_recoverable_player_shade_is_selected(string name, bool expected) =>
            Assert.Equal(expected, SpectatorShades.IsShade(name));
    }
}
