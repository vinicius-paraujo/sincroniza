using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Modding;
using Sincroniza.Core.Session;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Client.Session
{
    public sealed class CombatPlayers : MonoBehaviour
    {
        private readonly CombatRoster _remote = new CombatRoster();
        private IClientAddonNetworkSender<PacketId> _sender;
        private INetClient _network;
        private CombatStatus _sent;
        private uint _sequence;

        // The spectator flow sets this before returning to the arena; visibility does not determine eligibility.
        public bool Spectating { get; set; }
        public Sincroniza.Core.Bosses.FightRoster Fight { get; set; }
        public event System.Action Changed;

        public CombatStatus LocalStatus
        {
            get
            {
                if (Spectating) return CombatStatus.Spectating;
                var hero = HeroController.instance;
                if (hero == null) return CombatStatus.Unknown;
                if (hero.cState.dead || PlayerData.instance.health <= 0) return CombatStatus.Dead;
                return Fight?.LocalCanFight(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name) == false
                    ? CombatStatus.Spectating : CombatStatus.Alive;
            }
        }

        /// <summary>Whether the local knight only watches: in the spectator flow, or barred from the fight in its room.</summary>
        public bool LocalSpectates => LocalStatus == CombatStatus.Spectating;

        public CombatStatus StatusOf(ushort id)
        {
            var status = _remote.StatusOf(id);
            if (status != CombatStatus.Dead && Fight?.Active == true
                && !Fight.CanFight(id, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name)) return CombatStatus.Spectating;
            return status;
        }

        public static CombatPlayers Attach(IClientApi api, IClientAddonNetworkSender<PacketId> sender,
            IClientAddonNetworkReceiver<PacketId> receiver)
        {
            var host = new GameObject("Sincroniza Combat Players");
            DontDestroyOnLoad(host);
            var players = host.AddComponent<CombatPlayers>();
            players._sender = sender;
            players._network = api.NetClient;
            players.Register(api.ClientManager, receiver);
            return players;
        }

        private void Register(IClientManager manager, IClientAddonNetworkReceiver<PacketId> receiver)
        {
            receiver.RegisterPacketHandler<CombatStatePacket>(PacketId.CombatState, packet =>
            {
                // The authenticated server can report a state before HKMP creates that remote player.
                // Selection still enumerates manager.Players, so retaining it cannot create a phantom target.
                if (_remote.Update(packet.PlayerId, (CombatStatus)packet.Status, packet.Sequence)) Changed?.Invoke();
            });
            manager.PlayerDisconnectEvent += player => { if (player != null) _remote.Remove(player.Id); };
            manager.DisconnectEvent += () =>
            {
                _remote.Clear();
                _sent = CombatStatus.Unknown;
                Spectating = false;
            };
            manager.ConnectEvent += () => _sent = CombatStatus.Unknown;
            // Publish before the death animation, rather than waiting for its renderer to disappear.
            ModHooks.BeforePlayerDeadHook += () => Publish(CombatStatus.Dead);
        }

        private void Update() => Publish(LocalStatus);

        private void Publish(CombatStatus status)
        {
            if (!_network.IsConnected || status == CombatStatus.Unknown || status == _sent) return;
            _sent = status;
            _sender.SendSingleData(PacketId.CombatState, new CombatStatePacket { Status = (byte)status, Sequence = ++_sequence });
        }
    }
}
