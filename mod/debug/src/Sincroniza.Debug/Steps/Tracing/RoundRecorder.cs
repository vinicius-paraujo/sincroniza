using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Spectating;
using Sincroniza.Debug.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Starts recording, for the rest of the session, what a networked round needs to be judged: the network totals of
/// each link, the boss as this copy sees it, and the moments the session changes. All copies run on one machine
/// and share its clock, so the wall-clock time in every row lines the copies up without any alignment.
/// </summary>
public sealed class RecordRoundStep : IStep
{
    private readonly string _folder, _copy, _boss, _fsm;

    public RecordRoundStep(string folder, string copy, string boss, string fsm)
    {
        _folder = folder; _copy = copy; _boss = boss; _fsm = fsm;
    }

    public string Description => $"record network, {_boss} and the session timeline as {_copy}";

    public void Start()
    {
        RoundRecorder recorder = UnityEngine.Object.FindObjectOfType<RoundRecorder>();
        if (recorder == null)
        {
            recorder = new GameObject("Debug Round Recorder").AddComponent<RoundRecorder>();
            UnityEngine.Object.DontDestroyOnLoad(recorder.gameObject);
        }

        recorder.Begin(_folder, _copy, _boss, _fsm);
    }

    public StepResult Poll() => StepResult.Succeeded($"recording into {_folder}");
}

/// <summary>
/// Writes five files: network.csv and network-kinds.csv once per second with the running totals of each link,
/// boss.csv once per second and boss-states.csv on every state change of the boss's machine, and timeline.csv
/// whenever something in the session changes, and view.csv once per second with what the screen shows. It only
/// reads the game and the mods.
/// </summary>
public sealed class RoundRecorder : MonoBehaviour
{
    private string _folder, _copy, _boss, _fsm;
    private float _nextSample;
    private readonly Dictionary<string, string> _last = new Dictionary<string, string>();
    private string _bossState;

    public void Begin(string folder, string copy, string boss, string fsm)
    {
        Directory.CreateDirectory(folder);
        _folder = folder; _copy = copy; _boss = boss; _fsm = fsm;
        _bossState = null;
        _last.Clear();
        Event("recording", $"{boss}/{fsm}");
    }

    /// <summary>
    /// Adds a moment that another step causes, such as a change of the simulated packet loss, to the timeline of
    /// the recorder that is running, if any.
    /// </summary>
    public static void Note(string kind, string detail)
    {
        RoundRecorder recorder = FindObjectOfType<RoundRecorder>();
        if (recorder != null && recorder._folder != null) recorder.Event(kind, detail);
    }

    private static string Now => DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    private void Append(string file, string header, string line)
    {
        string path = Path.Combine(_folder, file);
        if (!File.Exists(path)) File.AppendAllText(path, header + "\n");
        File.AppendAllText(path, line + "\n");
    }

    private void Event(string kind, string detail) =>
        Append("timeline.csv", "time,copy,event,detail", $"{Now},{_copy},{kind},{detail?.Replace(',', ';')}");

    private void Update()
    {
        if (_folder == null) return;
        Guard("timeline", WatchTimeline);
        Guard("boss state", WatchBossState);
        Guard("view changes", WatchView);
        if (Time.unscaledTime < _nextSample) return;
        _nextSample = Time.unscaledTime + 1f;
        Guard("network", SampleNetwork);
        Guard("boss", SampleBoss);
        Guard("view", SampleView);
    }

    private float? _darkSince;

    // The camera's fade machine rests in Normal whenever the room is visible; any other state covers the screen.
    private static string FadeState => GameCameras.instance?.cameraFadeFSM?.ActiveStateName ?? "";

    private void WatchView()
    {
        HeroController hero = HeroController.instance;
        Changed("fade", FadeState, "fade");
        Changed("control", hero == null ? "" : $"input {hero.acceptingInput}; relinquished {hero.controlReqlinquished}", "control");
        Changed("transition", (hero != null && hero.cState.transitioning).ToString(), "transition");
        bool dark = Game.InGame && FadeState != "" && FadeState != "Normal";
        if (dark && _darkSince == null) _darkSince = Time.unscaledTime;
        if (!dark && _darkSince is float since)
        {
            Event("dark-end", (Time.unscaledTime - since).ToString("F1", CultureInfo.InvariantCulture));
            _darkSince = null;
        }
    }

    /// <summary>
    /// What this copy shows, once per second: the room, the fade covering the screen, where the camera is, who it
    /// follows, the knight's own state and which remote players are drawn.
    /// </summary>
    private void SampleView()
    {
        HeroController hero = HeroController.instance;
        SpectatorClient spectator = UnityEngine.Object.FindObjectOfType<SpectatorClient>();
        Hkmp.Api.Client.IClientManager manager = HkmpMenu.Find().ClientManager;
        Vector3 camera = GameManager.instance?.cameraCtrl != null ? GameManager.instance.cameraCtrl.transform.position : Vector3.zero;
        Vector3 knight = hero != null ? hero.transform.position : Vector3.zero;
        string watched = spectator?.WatchedPlayerId is ushort id ? manager.GetPlayer(id)?.Username ?? $"#{id}" : "";
        string shown = string.Join(" ", manager.Players.Where(player => player.IsInLocalScene)
            .Select(player => $"{player.Username}:{(player.PlayerContainer != null && player.PlayerContainer.activeSelf ? "shown" : "hidden")}"));
        float dark = _darkSince is float since ? Time.unscaledTime - since : 0f;
        Append("view.csv", "time,copy,scene,fade,dark_s,phase,watched,camera_ready,cam_x,cam_y,hero_x,hero_y,hero_drawn,dead,hp,input,transitioning,players",
            string.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3},{4:F1},{5},{6},{7},{8:F1},{9:F1},{10:F1},{11:F1},{12},{13},{14},{15},{16},{17}",
                Now, _copy, Game.InGame ? Game.Scene : "(none)", FadeState, dark, spectator?.Phase, watched, spectator?.CameraReady,
                camera.x, camera.y, knight.x, knight.y, hero?.GetComponent<MeshRenderer>()?.enabled, hero != null && hero.cState.dead,
                PlayerData.instance?.health, hero != null && hero.acceptingInput, hero != null && hero.cState.transitioning, shown));
    }

    // A failure to read one part is logged once and leaves the others recording.
    private readonly HashSet<string> _failed = new HashSet<string>();

    private void Guard(string part, Action read)
    {
        try { read(); }
        catch (Exception e)
        {
            if (_failed.Add(part)) Modding.Logger.Log($"[Sincroniza Debug] Round recorder could not read the {part}: {e}");
        }
    }

    private void Changed(string key, string value, string kind)
    {
        if (_last.TryGetValue(key, out string before) && before == value) return;
        bool first = !_last.ContainsKey(key);
        _last[key] = value;
        // The first reading only goes in when it says something: a state that has not begun is not an event.
        if (!first || (value != "False" && value != "")) Event(kind, value);
    }

    private void WatchTimeline()
    {
        Changed("scene", Game.InGame ? Game.Scene : "(none)", "room");
        Changed("sceneHost", HkmpMenu.Find().ClientManager.IsSceneHost.ToString(), "scene-host");
        // HKMP's player list and Sincroniza's player count must agree before a fight can wait for everyone.
        Changed("players", $"hkmp {HkmpMenu.Find().ClientManager.Players.Count} others; sincroniza N={BarrierProbe.Client?.RequiredPlayers}", "players");

        BarrierClient barrier = UnityEngine.Object.FindObjectOfType<BarrierInput>() != null ? BarrierProbe.Client : null;
        Changed("waiting", (barrier?.WaitingAt != null).ToString(), "waiting");
        Text countdown = UnityEngine.Object.FindObjectOfType<WaitingIndicator>()?.GetComponentsInChildren<Text>()
            .FirstOrDefault(text => text.name == "Countdown" && text.enabled);
        Changed("countdown", countdown?.text ?? "", "countdown");

        SpectatorClient spectator = UnityEngine.Object.FindObjectOfType<SpectatorClient>();
        Changed("fight", spectator?.Fight?.Active == true ? $"{spectator.Fight.FightId}#{spectator.Fight.Instance}" : "", "fight");
        Changed("spectator", spectator?.Phase.ToString() ?? "", "spectator");
        string watched = spectator?.WatchedPlayerId is ushort id
            ? HkmpMenu.Find().ClientManager.GetPlayer(id)?.Username ?? $"#{id}" : "";
        Changed("watched", watched, "target");

        HeroController hero = HeroController.instance;
        Changed("dead", (hero != null && hero.cState.dead).ToString(), "death");
        Changed("bench", (PlayerData.instance != null && PlayerData.instance.atBench).ToString(), "bench");

        HealthManager boss = BarrierProbe.LiveBoss(_boss);
        Changed("bossDead", (boss != null && boss.hp <= 0 || boss != null && _last.ContainsKey("bossSeen") && !boss.gameObject.activeInHierarchy).ToString(), "boss-dead");
        if (boss != null && boss.gameObject.activeInHierarchy) _last["bossSeen"] = "True";
    }

    // HKMP does not run the boss's state machine on a replica, so the animation clip, which it does replicate, is
    // what both sides can be compared by; the host's state is kept beside it.
    private static string Clip(HealthManager boss) => boss?.GetComponent<tk2dSpriteAnimator>()?.CurrentClip?.name;

    private void WatchBossState()
    {
        HealthManager boss = BarrierProbe.LiveBoss(_boss);
        string clip = Clip(boss);
        if (clip == null || clip == _bossState) return;
        _bossState = clip;
        Append("boss-states.csv", "time,copy,clip,state,host", $"{Now},{_copy},{clip},"
            + $"{BarrierProbe.Machine(_boss, _fsm)?.ActiveStateName},{HkmpMenu.Find().ClientManager.IsSceneHost}");
    }

    private void SampleBoss()
    {
        HealthManager boss = BarrierProbe.LiveBoss(_boss);
        if (boss == null) return;
        Vector2 position = boss.transform.position;
        Append("boss.csv", "time,copy,active,hp,state,clip,x,y,host", string.Format(CultureInfo.InvariantCulture,
            "{0},{1},{2},{3},{4},{5},{6:F2},{7:F2},{8}", Now, _copy, boss.gameObject.activeInHierarchy, boss.hp,
            BarrierProbe.Machine(_boss, _fsm)?.ActiveStateName, Clip(boss), position.x, position.y,
            HkmpMenu.Find().ClientManager.IsSceneHost));
    }

    private static readonly string[] Counters =
    {
        "BytesSent", "DatagramsSent", "PacketsSent", "FragmentedPacketsSent", "FragmentsSent",
        "BytesReceived", "DatagramsReceived", "PacketsReceived", "DuplicatePackets", "LatePackets",
        "PacketsLost", "ReliablePacketsLost", "LostPacketsConfirmedLate", "ResentData", "ResentDataDropped",
        "FragmentedPacketsReassembled", "FragmentedPacketsExpired", "FragmentedPacketsEvicted",
        // Current sizes rather than totals, so that a list that keeps growing shows over a long session.
        "PendingResends", "UnconfirmedPackets"
    };

    private void SampleNetwork()
    {
        string now = Now;
        foreach (NetworkSampler.Link link in NetworkSampler.Read())
        {
            Append("network.csv", "time,copy,link,rtt," + string.Join(",", Counters),
                $"{now},{_copy},{link.Name},{link.Rtt}," + string.Join(",", Counters.Select(name =>
                    link.Totals.TryGetValue(name, out long total) ? total.ToString(CultureInfo.InvariantCulture) : "")));
            foreach (KeyValuePair<string, long> kind in link.SentBytesByKind)
            {
                Append("network-kinds.csv", "time,copy,link,kind,bytes", $"{now},{_copy},{link.Name},{kind.Key},{kind.Value}");
            }
        }
    }
}
