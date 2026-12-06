namespace Sincroniza.Protocol;

/// <summary>
/// Identifiers of the packets exchanged between the Sincroniza client and server addons.
/// Values are part of the protocol: never reorder or reuse them within a major version.
/// </summary>
public enum PacketId
{
    Hello = 0,
    PlayerCount = 1,
    BarrierUpdate = 2,
    BarrierStatus = 3,
    BarrierRelease = 4,
    CombatState = 5,
    FightState = 6,
    FightEnd = 7,
    BenchRest = 8,
    SeatRequest = 9,
    SeatAssigned = 10,
    SeatRelease = 11,
    WalletHello = 12,
    WalletRequest = 13,
    WalletState = 14,
    EnemyCoinSpawn = 15,
    EnemyCoinCollect = 16,
    EnemyCoinCollected = 17,
    VisualChoice = 18,
    VisualState = 19,
    FightRoster = 20,
    BarrierCountdown = 21,
    FlightReport = 22,
    FlightClock = 23,
    FlightCapture = 24,
    Helper = 25,
    FalseSpell = 26,
    BossDeath = 27,
    VisualStateRequest = 28,
    SourceRequest = 29,
    SourceReply = 30,
    SourceTaken = 31,
    CounterRequest = 32,
    CounterReply = 33,
    Counters = 34,
    PurchaseRequest = 35,
    PurchaseReply = 36,
    EnemyCoinRest = 37,
    EnemyCoinRefused = 38,
    RewardCount = 39,
}
