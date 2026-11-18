using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>Expects this player to hold, or not to hold, the scene host role for one second while connected.</summary>
    public sealed class ExpectSceneHostStep : IStep
    {
        private readonly bool _host;
        private float _since;

        public ExpectSceneHostStep(bool host) => _host = host;

        public string Description => $"expect to {(_host ? "be" : "not be")} the scene host for one second";

        public void Start() => _since = Time.unscaledTime;

        public StepResult Poll()
        {
            var menu = HkmpMenu.Find();
            var host = menu.Connected && menu.ClientManager.IsSceneHost;
            if (!menu.Connected || host != _host) _since = Time.unscaledTime;
            return menu.Connected && host == _host && Time.unscaledTime - _since >= 1f
                ? StepResult.Succeeded($"scene host {host}")
                : StepResult.Waiting($"scene host {host}, client {menu.Status}");
        }
    }
}
