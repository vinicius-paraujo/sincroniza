using System.Collections.Generic;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Visuals;
using UnityEngine;
using Xunit;

namespace Sincroniza.Visuals.Tests;

public sealed class BodyContinuityTests
{
    private readonly VisualSheets _sheets = new VisualSheets();
    public BodyContinuityTests() { VisualBody.Register(); _sheets.Add(S(1)); _sheets.Add(S(2)); }

    // Variant 1 of a catalog skin, or the game's knight for 0.
    private static SkinChoice S(int skin) => skin == 0 ? SkinChoice.Default : new SkinChoice((ushort)skin, 1);

    [Fact]
    public void Every_material_assignment_already_contains_the_selected_atlas()
    {
        GameObject body = Body();
        VisualBody.Apply(body, _sheets, S(1));
        Renderer renderer = body.GetComponent<Renderer>();
        tk2dSpriteAnimator animator = body.GetComponent<tk2dSpriteAnimator>();
        tk2dSprite sprite = body.GetComponent<tk2dSprite>();
        foreach (string name in new[] { "Idle", "Sprint", "Idle", "Sprint", "Idle" })
        {
            Texture expected = _sheets.Texture(S(1), name == "Sprint");
            renderer.Assigned = material => Assert.Same(expected, material.mainTexture);
            sprite.SetFrame(animator.GetClipByName(name).frames[0].spriteCollection);
            Assert.Same(expected, renderer.Effective);
        }
    }

    [Fact]
    public void Replacing_and_clearing_effect_blocks_never_removes_the_skin()
    {
        GameObject body = Body();
        VisualBody.Apply(body, _sheets, S(2));
        Renderer renderer = body.GetComponent<Renderer>();
        renderer.Block = new Dictionary<string, object> { ["_FlashAmount"] = 0.75f, ["_FlashColor"] = "white" };
        Assert.Same(_sheets.Texture(S(2), false), renderer.Effective);
        Assert.Equal(0.75f, renderer.Block["_FlashAmount"]);
        Assert.Equal("white", renderer.Block["_FlashColor"]);
        renderer.Block.Clear();
        Assert.Same(_sheets.Texture(S(2), false), renderer.Effective);
    }

    [Fact]
    public void Two_players_share_source_assets_without_sharing_their_private_materials()
    {
        GameObject first = Body();
        GameObject second = Body(first.GetComponent<tk2dSprite>().Collection);
        Material native = first.GetComponent<tk2dSprite>().GetCurrentSpriteDef().materialInst;
        Texture original = native.mainTexture;
        VisualBody.Apply(first, _sheets, S(1));
        VisualBody.Apply(second, _sheets, S(2));
        Assert.Same(original, native.mainTexture);
        Assert.NotSame(first.GetComponent<Renderer>().sharedMaterial, second.GetComponent<Renderer>().sharedMaterial);
        Assert.Same(_sheets.Texture(S(1), false), first.GetComponent<Renderer>().Effective);
        Assert.Same(_sheets.Texture(S(2), false), second.GetComponent<Renderer>().Effective);
        VisualBody.Apply(first, _sheets, S(0));
        Assert.Same(native, first.GetComponent<Renderer>().sharedMaterial);
        Assert.Same(_sheets.Texture(S(2), false), second.GetComponent<Renderer>().Effective);
    }

    [Fact]
    public void A_pooled_body_changes_owner_without_a_frame_of_the_previous_choice()
    {
        GameObject body = Body();
        foreach (int choice in new[] { 1, 2, 0, 1 })
        {
            VisualBody.Apply(body, _sheets, S(choice));
            Assert.Same(_sheets.Texture(S(choice), false) ?? body.GetComponent<tk2dSprite>().GetCurrentSpriteDef().materialInst.mainTexture,
                body.GetComponent<Renderer>().Effective);
        }
    }

    [Fact]
    public void Unsupported_collections_and_missing_art_use_the_native_material()
    {
        GameObject body = Body();
        VisualBody.Apply(body, _sheets, S(1));
        tk2dSpriteCollectionData slug = Collection();
        body.GetComponent<tk2dSprite>().SetFrame(slug);
        Assert.Same(slug.Definition.materialInst, body.GetComponent<Renderer>().sharedMaterial);
        body.GetComponent<tk2dSprite>().SetFrame(body.GetComponent<tk2dSpriteAnimator>().GetClipByName("Idle").frames[0].spriteCollection);
        Assert.Same(_sheets.Texture(S(1), false), body.GetComponent<Renderer>().Effective);
        VisualBody.Apply(body, _sheets, S(255));
        Assert.Same(body.GetComponent<tk2dSprite>().GetCurrentSpriteDef().materialInst, body.GetComponent<Renderer>().sharedMaterial);
    }

    [Fact]
    public void A_replaced_source_material_preserves_the_choice_and_its_own_properties()
    {
        GameObject body = Body();
        VisualBody.Apply(body, _sheets, S(1));
        tk2dSprite sprite = body.GetComponent<tk2dSprite>();
        tk2dSpriteDefinition definition = sprite.GetCurrentSpriteDef();
        Material original = definition.materialInst;
        var replacement = new Material { mainTexture = new Texture(), Flash = 0.6f };
        definition.materialInst = replacement;
        body.GetComponent<Renderer>().Assigned = value => Assert.Same(_sheets.Texture(S(1), false), value.mainTexture);
        sprite.SetFrame(sprite.Collection);
        Assert.Equal(0.6f, body.GetComponent<Renderer>().sharedMaterial.Flash);
        Assert.NotSame(_sheets.Texture(S(1), false), original.mainTexture);
        Assert.NotSame(_sheets.Texture(S(1), false), replacement.mainTexture);
    }

    [Fact]
    public void Repeated_frames_reuse_materials_and_cleanup_releases_only_owned_materials()
    {
        GameObject body = Body();
        VisualBody.Apply(body, _sheets, S(1));
        Renderer renderer = body.GetComponent<Renderer>();
        Material material = renderer.sharedMaterial;
        tk2dSprite sprite = body.GetComponent<tk2dSprite>();
        Material source = sprite.GetCurrentSpriteDef().materialInst;
        source.Flash = 0.4f;
        for (int i = 0; i < 20; i++) sprite.SetFrame(sprite.Collection);
        Assert.Same(material, renderer.sharedMaterial);
        Assert.Equal(0.4f, material.Flash);
        Object.Destroy(body.GetComponent<VisualBody>());
        Assert.True(material.Destroyed);
        Assert.False(source.Destroyed);
        Assert.Same(source, renderer.sharedMaterial);
    }

    [Fact]
    public void A_body_reports_the_skin_its_renderer_shows_and_loses_it_when_the_renderer_changes()
    {
        GameObject body = Body();
        var visual = VisualBody.Of(body);
        visual.Show(_sheets, S(1));
        Assert.True(visual.Shows(_sheets, S(1)));
        Assert.False(visual.Shows(_sheets, S(2)));
        body.GetComponent<Renderer>().sharedMaterial = body.GetComponent<tk2dSprite>().GetCurrentSpriteDef().materialInst;
        Assert.False(visual.Shows(_sheets, S(1)));
        visual.Show(_sheets, S(1));
        Assert.True(visual.Shows(_sheets, S(1)));
    }

    [Fact]
    public void A_frame_of_another_collection_is_reported_and_never_counts_as_the_skin()
    {
        GameObject body = Body();
        var visual = VisualBody.Of(body);
        visual.Show(_sheets, S(1));
        body.GetComponent<tk2dSprite>().SetFrame(Collection());
        Assert.True(visual.InOtherCollection);
        Assert.False(visual.Shows(_sheets, S(1)));
    }

    [Fact]
    public void A_skin_without_its_own_sprint_shows_the_games_sprint_and_counts_it_as_shown()
    {
        _sheets.AddWithoutSprint(S(3));
        GameObject body = Body();
        var visual = VisualBody.Of(body);
        visual.Show(_sheets, S(3));
        tk2dSprite sprite = body.GetComponent<tk2dSprite>();
        tk2dSpriteAnimator animator = body.GetComponent<tk2dSpriteAnimator>();
        Assert.Same(_sheets.Texture(S(3), false), body.GetComponent<Renderer>().Effective);
        Assert.False(visual.KeepsGameSheet(_sheets, S(3)));

        sprite.SetFrame(animator.GetClipByName("Sprint").frames[0].spriteCollection);
        Assert.Same(sprite.GetCurrentSpriteDef().materialInst, body.GetComponent<Renderer>().sharedMaterial);
        Assert.True(visual.KeepsGameSheet(_sheets, S(3)));
        Assert.False(visual.KeepsGameSheet(_sheets, S(1)));

        sprite.SetFrame(animator.GetClipByName("Idle").frames[0].spriteCollection);
        Assert.Same(_sheets.Texture(S(3), false), body.GetComponent<Renderer>().Effective);
    }

    private static tk2dSpriteCollectionData Collection() => new tk2dSpriteCollectionData
    {
        Definition = new tk2dSpriteDefinition { materialInst = new Material { mainTexture = new Texture() } }
    };
    private static GameObject Body(tk2dSpriteCollectionData knight = null)
    {
        var body = new GameObject();
        body.AddComponent<Renderer>();
        tk2dSprite sprite = body.AddComponent<tk2dSprite>();
        tk2dSpriteAnimator animator = body.AddComponent<tk2dSpriteAnimator>();
        animator.Clips["Idle"] = new tk2dSpriteAnimator.Clip { frames = new[] { new tk2dSpriteAnimator.Frame { spriteCollection = knight ?? Collection() } } };
        animator.Clips["Sprint"] = new tk2dSpriteAnimator.Clip { frames = new[] { new tk2dSpriteAnimator.Frame { spriteCollection = Collection() } } };
        sprite.SetFrame(animator.Clips["Idle"].frames[0].spriteCollection);
        return body;
    }
}
