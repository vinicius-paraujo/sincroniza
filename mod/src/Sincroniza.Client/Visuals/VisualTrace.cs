using System;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Visuals;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// The visuals' lines in the log. Each line stands for a transition or a change of sheet, never for a frame, and names
/// players by ID and skins by number only.
/// </summary>
internal sealed class VisualTrace
{
    private readonly ILog _log;

    public VisualTrace(ILog log) => _log = log;

    public void Installed() => _log.Info("Visuals button added to the pause menu.");

    public void InstallFailed(string cause, int total) =>
        _log.Warn(total == 0 ? $"Visuals button not added; the pause menu is unchanged: {cause}" : $"Visuals button still not added after {total} attempts: {cause}");

    public void InterfaceChanged() => _log.Info("The game rebuilt its interface; the visuals button will be added to the new pause menu.");

    public void RequestsAnswered(bool download) =>
        _log.Info(download ? "Other players' skins: download accepted." : "Other players' skins: refused for this session.");

    public void ScreenLeft(string reason) => _log.Info($"Visuals screen closed: {reason}.");

    public void ScreenBuilt(bool replaced) => _log.Info(replaced ? "Visuals screen rebuilt for the current interface." : "Visuals screen built.");

    public void Look(string body, string scene, BodyLook look) => _log.Info(look.State == LookState.Native
        ? $"Body {body} in {scene}: game knight, reason {look.Reason}."
        : $"Body {body} in {scene}: skin {look.Skin}.");

    public void Reapplied(string body, string scene, SkinChoice skin, int total) =>
        _log.Info(total == 0 ? $"Body {body} in {scene}: skin {skin} reapplied after the renderer lost it." : $"Body {body} in {scene}: skin {skin} reapplied {total} times.");

    public void ChoiceRequested(ushort player) => _log.Info($"Asked the server for the skin of player {player}.");

    public void ChoiceStored(ushort player, string visual, uint sequence) => _log.Info($"Player {player} wears skin {visual} (sequence {sequence}).");

    public void Failure(string owner, string state, Exception error, int total)
    {
        if (total == 0) _log.Error($"Visuals {owner} failed in state {state}; rebuilding from its sources: {error}");
        else _log.Error($"Visuals {owner} failed again ({total} times), last in state {state}: {error.GetType().Name}: {error.Message}");
    }

    public void ResetFailed(string owner, Exception error) => _log.Error($"Visuals {owner} could not return to its initial state: {error}");
}
