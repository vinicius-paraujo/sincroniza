using System;
using System.Collections.Generic;
using Hkmp.Api.Client;
using Sincroniza.Core.Barrier;
using Sincroniza.Core.Localization;
using UnityEngine;

namespace Sincroniza.Client.Spectating.Presentation;

// What the spectator sees and hears, so SpectatorClient only decides when each moment happens.
public sealed class SpectatorPresentation
{
    private const float EntrySeconds = 0.9f;
    private const float FarSwitchSeconds = 0.45f;

    private readonly Localizer _texts;
    private readonly SpectatorIndicator _indicator;
    private readonly DreamVignette _vignette;
    private readonly WhiteFade _white;
    private readonly DreamNailSound _sound = new DreamNailSound();
    private readonly SpectatorScreenClutter _clutter;

    public SpectatorPresentation(IClientManager manager, Localizer texts, Func<MaskOwner, Texture> maskAtlas)
    {
        _texts = texts;
        _indicator = SpectatorIndicator.Create(maskAtlas);
        _vignette = DreamVignette.Create();
        _white = WhiteFade.Create();
        _clutter = new SpectatorScreenClutter(manager);
    }

    public bool Gone => _indicator.Hidden && _vignette.Hidden;

    public void Enter(string watched)
    {
        _sound.Play();
        _white.ClearFromWhite(EntrySeconds);
        _vignette.Show();
        // Read on every entry, so the label follows a change of the game's language.
        _indicator.Show(_texts.Get("spectator.watching"), watched);
        _clutter.Hide();
    }

    // A nearby player is reached by the camera sliding; a distant one behind a quick white veil.
    public void Switch(string watched, int direction, bool far)
    {
        if (far) _white.ClearFromWhite(FarSwitchSeconds);
        _indicator.Switch(watched, direction);
    }

    public void ShowPlayers(IReadOnlyList<ushort> living, ushort? watched) => _indicator.ShowPlayers(living, watched);

    public void Keep() => _clutter.Keep();

    public void Exit()
    {
        _vignette.Hide();
        _indicator.Hide();
    }

    public void Restore()
    {
        Exit();
        _clutter.Restore();
    }
}
