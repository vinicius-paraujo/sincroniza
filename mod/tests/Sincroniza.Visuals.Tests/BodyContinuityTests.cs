using System.Collections.Generic;
using Sincroniza.Client.Visuals;
using UnityEngine;
using Xunit;

namespace Sincroniza.Visuals.Tests
{
    public sealed class BodyContinuityTests
    {
        private readonly VisualSheets _sheets = new VisualSheets();
        public BodyContinuityTests() { VisualBody.Register(); _sheets.Add(1); _sheets.Add(2); }

        [Fact]
        public void Every_material_assignment_already_contains_the_selected_atlas()
        {
            var body = Body();
            VisualBody.Apply(body, _sheets, 1);
            var renderer = body.GetComponent<Renderer>();
            var animator = body.GetComponent<tk2dSpriteAnimator>();
            var sprite = body.GetComponent<tk2dSprite>();
            foreach (var name in new[] { "Idle", "Sprint", "Idle", "Sprint", "Idle" })
            {
                var expected = _sheets.Texture(1, name == "Sprint");
                renderer.Assigned = material => Assert.Same(expected, material.mainTexture);
                sprite.SetFrame(animator.GetClipByName(name).frames[0].spriteCollection);
                Assert.Same(expected, renderer.Effective);
            }
        }

        [Fact]
        public void Replacing_and_clearing_effect_blocks_never_removes_the_skin()
        {
            var body = Body();
            VisualBody.Apply(body, _sheets, 2);
            var renderer = body.GetComponent<Renderer>();
            renderer.Block = new Dictionary<string, object> { ["_FlashAmount"] = 0.75f, ["_FlashColor"] = "white" };
            Assert.Same(_sheets.Texture(2, false), renderer.Effective);
            Assert.Equal(0.75f, renderer.Block["_FlashAmount"]);
            Assert.Equal("white", renderer.Block["_FlashColor"]);
            renderer.Block.Clear();
            Assert.Same(_sheets.Texture(2, false), renderer.Effective);
        }

        [Fact]
        public void Two_players_share_source_assets_without_sharing_their_private_materials()
        {
            var first = Body();
            var second = Body(first.GetComponent<tk2dSprite>().Collection);
            var native = first.GetComponent<tk2dSprite>().GetCurrentSpriteDef().materialInst;
            var original = native.mainTexture;
            VisualBody.Apply(first, _sheets, 1);
            VisualBody.Apply(second, _sheets, 2);
            Assert.Same(original, native.mainTexture);
            Assert.NotSame(first.GetComponent<Renderer>().sharedMaterial, second.GetComponent<Renderer>().sharedMaterial);
            Assert.Same(_sheets.Texture(1, false), first.GetComponent<Renderer>().Effective);
            Assert.Same(_sheets.Texture(2, false), second.GetComponent<Renderer>().Effective);
            VisualBody.Apply(first, _sheets, 0);
            Assert.Same(native, first.GetComponent<Renderer>().sharedMaterial);
            Assert.Same(_sheets.Texture(2, false), second.GetComponent<Renderer>().Effective);
        }

        [Fact]
        public void A_pooled_body_changes_owner_without_a_frame_of_the_previous_choice()
        {
            var body = Body();
            foreach (var choice in new byte[] { 1, 2, 0, 1 })
            {
                VisualBody.Apply(body, _sheets, choice);
                Assert.Same(_sheets.Texture(choice, false) ?? body.GetComponent<tk2dSprite>().GetCurrentSpriteDef().materialInst.mainTexture,
                    body.GetComponent<Renderer>().Effective);
            }
        }

        [Fact]
        public void Unsupported_collections_and_missing_art_use_the_native_material()
        {
            var body = Body();
            VisualBody.Apply(body, _sheets, 1);
            var slug = Collection();
            body.GetComponent<tk2dSprite>().SetFrame(slug);
            Assert.Same(slug.Definition.materialInst, body.GetComponent<Renderer>().sharedMaterial);
            body.GetComponent<tk2dSprite>().SetFrame(body.GetComponent<tk2dSpriteAnimator>().GetClipByName("Idle").frames[0].spriteCollection);
            Assert.Same(_sheets.Texture(1, false), body.GetComponent<Renderer>().Effective);
            VisualBody.Apply(body, _sheets, 255);
            Assert.Same(body.GetComponent<tk2dSprite>().GetCurrentSpriteDef().materialInst, body.GetComponent<Renderer>().sharedMaterial);
        }

        [Fact]
        public void A_replaced_source_material_preserves_the_choice_and_its_own_properties()
        {
            var body = Body();
            VisualBody.Apply(body, _sheets, 1);
            var sprite = body.GetComponent<tk2dSprite>();
            var definition = sprite.GetCurrentSpriteDef();
            var original = definition.materialInst;
            var replacement = new Material { mainTexture = new Texture(), Flash = 0.6f };
            definition.materialInst = replacement;
            body.GetComponent<Renderer>().Assigned = value => Assert.Same(_sheets.Texture(1, false), value.mainTexture);
            sprite.SetFrame(sprite.Collection);
            Assert.Equal(0.6f, body.GetComponent<Renderer>().sharedMaterial.Flash);
            Assert.NotSame(_sheets.Texture(1, false), original.mainTexture);
            Assert.NotSame(_sheets.Texture(1, false), replacement.mainTexture);
        }

        [Fact]
        public void Repeated_frames_reuse_materials_and_cleanup_releases_only_owned_materials()
        {
            var body = Body();
            VisualBody.Apply(body, _sheets, 1);
            var renderer = body.GetComponent<Renderer>();
            var material = renderer.sharedMaterial;
            var sprite = body.GetComponent<tk2dSprite>();
            var source = sprite.GetCurrentSpriteDef().materialInst;
            source.Flash = 0.4f;
            for (var i = 0; i < 20; i++) sprite.SetFrame(sprite.Collection);
            Assert.Same(material, renderer.sharedMaterial);
            Assert.Equal(0.4f, material.Flash);
            Object.Destroy(body.GetComponent<VisualBody>());
            Assert.True(material.Destroyed);
            Assert.False(source.Destroyed);
            Assert.Same(source, renderer.sharedMaterial);
        }

        private static tk2dSpriteCollectionData Collection() => new tk2dSpriteCollectionData
        {
            Definition = new tk2dSpriteDefinition { materialInst = new Material { mainTexture = new Texture() } }
        };
        private static GameObject Body(tk2dSpriteCollectionData knight = null)
        {
            var body = new GameObject();
            body.AddComponent<Renderer>();
            var sprite = body.AddComponent<tk2dSprite>();
            var animator = body.AddComponent<tk2dSpriteAnimator>();
            animator.Clips["Idle"] = new tk2dSpriteAnimator.Clip { frames = new[] { new tk2dSpriteAnimator.Frame { spriteCollection = knight ?? Collection() } } };
            animator.Clips["Sprint"] = new tk2dSpriteAnimator.Clip { frames = new[] { new tk2dSpriteAnimator.Frame { spriteCollection = Collection() } } };
            sprite.SetFrame(animator.Clips["Idle"].frames[0].spriteCollection);
            return body;
        }
    }
}
