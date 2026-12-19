using System;
using Modding;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug;

/// <summary>
/// Runs a scenario when the game is started with --sincroniza-scenario and stays idle otherwise.
/// </summary>
public sealed class SincronizaDebugMod : Mod
{
    public SincronizaDebugMod() : base("Sincroniza Debug")
    {
        LoadingCapture.StartIfRequested(Environment.GetCommandLineArgs());
    }

    public override string GetVersion() => "dev";

    public override void Initialize()
    {
        FlightMarkKey.Install();
        // The arena trace costs nothing outside a Battle Scene and explains fights that never start.
        DeathWatch.Install();
        CopyLog.Install();
        RetreatRecorderKey.Install();
        HitboxOverlay.Install();
        // A scenario never answers the welcome; the feedback step shows it when a capture needs it.
        bool scenario = ScenarioArguments.TryFindSession(Environment.GetCommandLineArgs(), out _)
            || ScenarioArguments.TryFind(Environment.GetCommandLineArgs(), out _);
        Sincroniza.Client.Feedback.FeedbackOverlay.WelcomeSuppressed = scenario;
        if (ScenarioArguments.TryFindSession(Environment.GetCommandLineArgs(), out string folder))
        {
            DeathWatch.Install();
            ScenarioSession.Listen(folder, Log);
            return;
        }
        if (!ScenarioArguments.TryFind(Environment.GetCommandLineArgs(), out string path))
        {
            return;
        }

        ScenarioSession.Start(path, Log);
    }
}
