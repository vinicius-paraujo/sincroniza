using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Sincroniza.GameFiles.Tests
{
    public class CurrencyFlowsMatchGameTests
    {
        internal static string IndexPath => typeof(CurrencyFlowsMatchGameTests).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "CurrencyIndex")?.Value;
        private static readonly Lazy<JArray> Fsms = new Lazy<JArray>(() => (JArray)JObject.Parse(File.ReadAllText(IndexPath))["fsms"]);

        [CurrencyIndexTheory]
        [InlineData("Menu_Title", "Text YN", "Dialogue Page Control", "Take Geo", "No")]
        [InlineData("Room_shop", "UI List", "Confirm Control", "Deduct Geo and set PD", "Reset")]
        [InlineData("Abyss_04", "Fountain Donation", "Conversation Control", "Partial Donate", "Talk Finish")]
        [InlineData("Abyss_04", "Fountain Donation", "Conversation Control", "Full Donation", "Talk Finish")]
        [InlineData("Fungus3_35", "Deposit Menu", "Menu Control", "Take Geo", "Menu Down")]
        [InlineData("Fungus3_35", "Withdraw Menu", "Menu Control", "Add Geo", "Menu Down")]
        [InlineData("Knight_Pickup", "Hero Death", "Hero Death Anim", "Remove Geo", "Remove Geo")]
        public void Native_payments_have_a_transition_to_hold_and_a_safe_decline_state(string scene, string obj, string fsm, string target, string declined)
        {
            var machine = Fsms.Value.First(item => (string)item["cena"] == scene && (string)item["objeto"] == obj && (string)item["fsm"] == fsm);
            var states = (JArray)machine["estados"];
            Assert.Contains(states, state => (string)state["nome"] == target);
            Assert.Contains(states, state => (string)state["nome"] == declined);
            Assert.Contains(states, state => ((JArray)state["transicoes"]).Any(transition => (string)transition[1] == target));
        }

        [CurrencyIndexTheory]
        [InlineData("Deposit Menu", "Increment Balance")]
        [InlineData("Withdraw Menu", "Decrement Balance")]
        public void Bank_transfers_write_the_balance_after_moving_geo(string obj, string stateName)
        {
            var fsm = Fsms.Value.First(item => (string)item["cena"] == "Fungus3_35" && (string)item["objeto"] == obj && (string)item["fsm"] == "Menu Control");
            var state = fsm["estados"].First(item => (string)item["nome"] == stateName);
            Assert.Contains(state["acoes"], action => (string)action["acao"] == "SetPlayerDataInt" && (string)action["params"]["intName"] == "bankerBalance");
        }
    }

    public sealed class CurrencyIndexTheoryAttribute : TheoryAttribute
    {
        public CurrencyIndexTheoryAttribute()
        {
            if (string.IsNullOrEmpty(CurrencyFlowsMatchGameTests.IndexPath) || !File.Exists(CurrencyFlowsMatchGameTests.IndexPath))
                Skip = "Currency index not found. Set SincronizaCurrencyIndex to check the installed game's payment flows.";
        }
    }
}
