using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Sincroniza.Client.Currency;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>One coin on the screen: the server's number for it, its value and where it rests.</summary>
internal readonly struct CoinSighting
{
    public readonly uint Id;
    public readonly int Value;
    public readonly Vector2 Position;

    public CoinSighting(uint id, int value, Vector2 position) { Id = id; Value = value; Position = position; }

    public override string ToString() => string.Format(CultureInfo.InvariantCulture, "#{0} value {1} at ({2:0.00}, {3:0.00})", Id, Value, Position.x, Position.y);

    public string ToLine() => string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3}", Id, Value, Position.x, Position.y);

    public static CoinSighting FromLine(string line)
    {
        string[] parts = line.Split(' ');
        return new CoinSighting(uint.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture),
            new Vector2(float.Parse(parts[2], CultureInfo.InvariantCulture), float.Parse(parts[3], CultureInfo.InvariantCulture)));
    }
}

/// <summary>The coins a player can see now, and whether they have stopped falling.</summary>
internal static class VisibleCoins
{
    private const float Resting = 0.05f;

    public static List<GeoControl> Controls() => Object.FindObjectsOfType<GeoControl>()
        .Where(coin => coin.gameObject.activeInHierarchy && coin.GetComponent<Renderer>().enabled).ToList();

    public static List<CoinSighting> Sightings() => Controls()
        .Select(coin => new CoinSighting(coin.GetComponent<EnemyCoinBody>()?.SharedId ?? 0, coin.sizes[coin.type].value, coin.transform.position))
        .OrderBy(coin => coin.Id).ThenBy(coin => coin.Position.x).ToList();

    // A coin is placed once the game that made it says where it stopped; until then another game may still move it.
    public static bool AllPlaced() => Controls().All(coin => coin.GetComponent<EnemyCoinBody>()?.Placed != false);

    public static bool AllResting() => Controls().All(coin => coin.GetComponent<Rigidbody2D>().velocity.magnitude < Resting);

    public static string Describe(IEnumerable<CoinSighting> coins) => string.Join("; ", coins.Select(coin => coin.ToString()));
}

/// <summary>
/// Waits for the coins on the screen to rest, then writes each one, so another player can compare. Every coin must
/// carry the server's number: a coin without one is a coin the other players never heard of.
/// </summary>
public sealed class ShareCoinsStep : IStep
{
    private const float SettleSeconds = 1.5f;
    private readonly string _path;
    private readonly int _minimum;
    private float _still = -1;

    public ShareCoinsStep(string path, int minimum) { _path = path; _minimum = minimum; }

    public string Description => $"share the resting coins as {Path.GetFileName(_path)}";
    public void Start() { }

    public StepResult Poll()
    {
        List<CoinSighting> coins = VisibleCoins.Sightings();
        if (coins.Count < _minimum || !VisibleCoins.AllResting() || !VisibleCoins.AllPlaced() || coins.Any(coin => coin.Id == 0))
        {
            _still = -1;
            return StepResult.Waiting($"{coins.Count} coins, {coins.Count(coin => coin.Id == 0)} without a number: {VisibleCoins.Describe(coins)}");
        }
        if (_still < 0) _still = Time.unscaledTime;
        if (Time.unscaledTime - _still < SettleSeconds) return StepResult.Waiting($"{coins.Count} coins settling");
        Directory.CreateDirectory(Path.GetDirectoryName(_path));
        File.WriteAllLines(_path, coins.Select(coin => coin.ToLine()).ToArray());
        return StepResult.Succeeded($"{coins.Count} coins, value {coins.Sum(coin => coin.Value)}: {VisibleCoins.Describe(coins)}");
    }
}

/// <summary>
/// Expects this player to see exactly the coins another player shared: the same numbers, the same values and each
/// one resting within a small distance of where the other player sees it.
/// </summary>
public sealed class ExpectSharedCoinsStep : IStep
{
    // Every game places a coin where the game that made it saw it stop; only rounding may differ.
    private const float Tolerance = 0.05f;
    private const float SettleSeconds = 1.5f;
    private readonly string _path;
    private float _since = -1;

    public ExpectSharedCoinsStep(string path) => _path = path;

    public string Description => $"expect the coins shared as {Path.GetFileName(_path)}";
    public void Start() { }

    public StepResult Poll()
    {
        if (!File.Exists(_path)) return StepResult.Waiting("the other player has not shared its coins");
        var theirs = File.ReadAllLines(_path).Where(line => line.Length > 0)
            .Select(CoinSighting.FromLine).ToDictionary(coin => coin.Id);
        List<CoinSighting> mine = VisibleCoins.Sightings();
        string verdict = Compare(mine, theirs, out bool same);
        if (!same || !VisibleCoins.AllResting())
        {
            _since = -1;
            return StepResult.Waiting(verdict);
        }
        if (_since < 0) _since = Time.unscaledTime;
        return Time.unscaledTime - _since >= SettleSeconds ? StepResult.Succeeded(verdict) : StepResult.Waiting(verdict);
    }

    private static string Compare(List<CoinSighting> mine, Dictionary<uint, CoinSighting> theirs, out bool same)
    {
        var lines = new List<string>();
        same = mine.Count == theirs.Count;
        foreach (CoinSighting coin in mine)
        {
            if (!theirs.TryGetValue(coin.Id, out CoinSighting other))
            {
                same = false;
                lines.Add($"{coin} not seen by the other player");
                continue;
            }
            float gap = Vector2.Distance(coin.Position, other.Position);
            bool match = coin.Value == other.Value && gap <= Tolerance;
            same &= match;
            lines.Add(string.Format(CultureInfo.InvariantCulture, "{0} vs ({1:0.00}, {2:0.00}) value {3}: gap {4:0.00}{5}",
                coin, other.Position.x, other.Position.y, other.Value, gap, match ? "" : " MISMATCH"));
        }
        foreach (uint missing in theirs.Keys.Except(mine.Select(coin => coin.Id)))
        {
            same = false;
            lines.Add($"{theirs[missing]} missing here");
        }
        return $"{mine.Count} here, {theirs.Count} there, value {mine.Sum(coin => coin.Value)} vs {theirs.Values.Sum(coin => coin.Value)}: {string.Join("; ", lines)}";
    }
}

/// <summary>Expects no coin on the screen for a while, after another player picked them all up.</summary>
public sealed class ExpectNoCoinsStep : IStep
{
    private const float HoldSeconds = 2f;
    private float _since = -1;

    public string Description => "expect no coin on the screen";
    public void Start() { }

    public StepResult Poll()
    {
        List<CoinSighting> coins = VisibleCoins.Sightings();
        if (coins.Count > 0)
        {
            _since = -1;
            return StepResult.Waiting($"{coins.Count} coins left: {VisibleCoins.Describe(coins)}");
        }
        if (_since < 0) _since = Time.unscaledTime;
        return Time.unscaledTime - _since >= HoldSeconds ? StepResult.Succeeded("no coin for 2 s") : StepResult.Waiting("no coin");
    }
}


/// <summary>
/// Opens a chest the way a player does: the knight walks to it and strikes it with the nail until it opens, so the
/// chest's own machine flings its coins.
/// </summary>
public sealed class WalkStrikeChestStep : IStep, System.IDisposable
{
    private const float Reach = 1.0f;
    private const float Interval = 0.45f;
    private const float GiveUpSeconds = 15f;
    private readonly string _name;
    private VirtualPad _pad;
    private float _started, _lastAttack;
    private int _attacks;

    public WalkStrikeChestStep(string name) => _name = name;

    public string Description => $"walk to {_name} and open it with the nail";

    public void Start() => _started = Time.unscaledTime;

    private PlayMakerFSM Machine() => Object.FindObjectsOfType<PlayMakerFSM>()
        .FirstOrDefault(fsm => fsm.gameObject.name == _name && fsm.FsmName == "Chest Control");

    private float Offset(HeroController hero, PlayMakerFSM chest)
    {
        Bounds box = chest.GetComponent<Collider2D>().bounds;
        float x = hero.transform.position.x;
        return x < box.min.x ? box.min.x - x : x > box.max.x ? box.max.x - x : 0f;
    }

    public StepResult Poll()
    {
        PlayMakerFSM chest = Machine();
        if (!Game.InControl || chest == null) return StepResult.Waiting(Game.Describe());
        HeroController hero = HeroController.instance;
        string state = chest.ActiveStateName;
        if (state == "Open" || state == "Spawn Items" || state == "Opened")
            return StepResult.Succeeded($"opened after {_attacks} attacks, state {state}, knight at {(Vector2)hero.transform.position}");
        // Opened by the other player first: this game shows it open without paying, which is what a race must end in.
        if (state == "Activated")
            return StepResult.Succeeded($"already opened by another player after {_attacks} attacks");
        if (_pad == null) _pad = new VirtualPad(k => Mathf.Abs(Offset(k, Machine())) <= Reach ? 0f : Mathf.Sign(Offset(k, Machine())));
        _pad.Update(hero);
        float offset = Offset(hero, chest);
        if (Mathf.Abs(offset) <= Reach && Time.unscaledTime - _lastAttack > Interval)
        {
            _lastAttack = Time.unscaledTime;
            _attacks++;
            _pad.Attack(hero, offset);
        }
        if (Time.unscaledTime - _started > GiveUpSeconds)
            return StepResult.Inconclusive($"still {state} after {_attacks} attacks; knight at {(Vector2)hero.transform.position}, offset {offset:F2}");
        return StepResult.Waiting($"state {state}, offset {offset:F2}");
    }

    public void Dispose() { _pad?.Dispose(); _pad = null; }
}

/// <summary>
/// Picks up some of the coins on the screen through the game's own pickup: the odd-numbered ones, the even-numbered
/// ones or all of them, so two players can share one pile.
/// </summary>
public sealed class CollectCoinsStep : IStep
{
    private readonly string _part;

    public CollectCoinsStep(string part)
    {
        if (part != "odd" && part != "even" && part != "all") throw new ScenarioException("Collect the odd, even or all coins.");
        _part = part;
    }

    public string Description => $"pick up the {_part} coins";
    public void Start() { }

    public StepResult Poll()
    {
        Collider2D heroBox = HeroController.instance.GetComponentsInChildren<Collider2D>(true).First(collider => collider.CompareTag("HeroBox"));
        var taken = new List<CoinSighting>();
        foreach (GeoControl coin in VisibleCoins.Controls())
        {
            uint id = coin.GetComponent<EnemyCoinBody>()?.SharedId ?? 0;
            if (_part == "odd" && id % 2 == 0 || _part == "even" && id % 2 == 1) continue;
            taken.Add(new CoinSighting(id, coin.sizes[coin.type].value, coin.transform.position));
            coin.SendMessage("OnTriggerEnter2D", heroBox);
        }
        return StepResult.Succeeded($"picked up {taken.Count} coins, value {taken.Sum(coin => coin.Value)}: {VisibleCoins.Describe(taken)}");
    }
}


/// <summary>The server's coin lines in this copy's mod log, which runs the server.</summary>
internal static class CoinLedger
{
    public static int Mark;

    public static string[] Lines()
    {
        string file = TraceModLogStep.CurrentFile;
        if (file == null) throw new ScenarioException("traceModLog must run before reading the coin ledger");
        using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var reader = new StreamReader(stream))
            return reader.ReadToEnd().Split('\n').Where(line => line.Contains("[Server] Coin #")).ToArray();
    }
}

/// <summary>Marks where the server's coin lines stand, so a later check reads only what came after.</summary>
public sealed class MarkCoinLedgerStep : IStep
{
    public string Description => "mark the server's coin ledger";
    public void Start() { }

    public StepResult Poll()
    {
        CoinLedger.Mark = CoinLedger.Lines().Length;
        return StepResult.Succeeded($"{CoinLedger.Mark} coin lines so far");
    }
}

/// <summary>
/// Since the mark, the server must have announced coins worth exactly what the source holds, paid each one once,
/// and the shared wallet must have grown by what it paid, including coins caught while they were still falling.
/// </summary>
public sealed class ExpectCoinLedgerStep : IStep
{
    private readonly int _worth;

    public ExpectCoinLedgerStep(int worth) => _worth = worth;

    public string Description => $"expect the server to announce and pay coins worth {_worth}, each once";
    public void Start() { }

    public StepResult Poll()
    {
        string[] lines = CoinLedger.Lines().Skip(CoinLedger.Mark).ToArray();
        var announced = lines.Select(line => System.Text.RegularExpressions.Regex.Match(line, @"Coin #(\d+) worth (\d+) announced by player (\d+)"))
            .Where(match => match.Success).Select(match => (Id: match.Groups[1].Value, Value: int.Parse(match.Groups[2].Value), Player: match.Groups[3].Value)).ToList();
        var paid = lines.Select(line => System.Text.RegularExpressions.Regex.Match(line, @"Coin #(\d+) worth (\d+) paid"))
            .Where(match => match.Success).Select(match => match.Groups[1].Value).ToList();
        int worth = announced.Sum(coin => coin.Value);
        int paidWorth = announced.Where(coin => paid.Contains(coin.Id)).Sum(coin => coin.Value);
        var twice = paid.GroupBy(id => id).Where(group => group.Count() > 1).Select(group => "#" + group.Key).ToList();
        int geo = PlayerData.instance.GetInt("geo") - (RecordPlayerDataStep.Recorded.TryGetValue("geo", out int before) ? before : 0);
        string verdict = $"announced {announced.Count} coins worth {worth} ({string.Join(", ", announced.GroupBy(coin => coin.Player).Select(group => $"player {group.Key}: {group.Count()}"))}), " +
            $"paid {paid.Count} worth {paidWorth}, wallet +{geo}{(twice.Count > 0 ? ", paid twice: " + string.Join(" ", twice) : "")}";
        if (worth > _worth || twice.Count > 0 || paid.Count > announced.Count) return StepResult.Failed(verdict);
        return worth == _worth && paidWorth == worth && geo == worth ? StepResult.Succeeded(verdict) : StepResult.Waiting(verdict);
    }
}

/// <summary>Writes this player's geo, so the other player can check that the shared wallet reads the same.</summary>
public sealed class ShareGeoStep : IStep
{
    private readonly string _path;
    public ShareGeoStep(string path) => _path = path;
    public string Description => $"share geo as {Path.GetFileName(_path)}";
    public void Start() { }

    public StepResult Poll()
    {
        int geo = PlayerData.instance.GetInt("geo");
        Directory.CreateDirectory(Path.GetDirectoryName(_path));
        File.WriteAllText(_path, geo.ToString(CultureInfo.InvariantCulture));
        return StepResult.Succeeded($"geo {geo}");
    }
}

/// <summary>Expects this player's geo to equal what the other player shared.</summary>
public sealed class ExpectSharedGeoStep : IStep
{
    private readonly string _path;
    public ExpectSharedGeoStep(string path) => _path = path;
    public string Description => $"expect geo equal to {Path.GetFileName(_path)}";
    public void Start() { }

    public StepResult Poll()
    {
        if (!File.Exists(_path)) return StepResult.Waiting("the other player has not shared its geo");
        int theirs = int.Parse(File.ReadAllText(_path), CultureInfo.InvariantCulture);
        int mine = PlayerData.instance.GetInt("geo");
        return mine == theirs ? StepResult.Succeeded($"geo {mine} on both") : StepResult.Waiting($"geo {mine} here, {theirs} there");
    }
}
