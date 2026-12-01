using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Modding;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Reads the running totals HKMP keeps for each side of its connections. They are internal to HKMP, so they are
/// found by reflection; reading them never touches the connection itself.
/// </summary>
internal static class NetworkSampler
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>One side of one connection: its totals, and the round trip its sender measures.</summary>
    internal sealed class Link
    {
        public string Name;
        public int Rtt;
        public readonly Dictionary<string, long> Totals = new Dictionary<string, long>();
        public readonly Dictionary<string, long> SentBytesByKind = new Dictionary<string, long>();
    }

    /// <summary>
    /// The links of this copy: the client's connection to the server, and, on the copy that hosts, the server's
    /// connection to each player, named after the player's ID.
    /// </summary>
    public static List<Link> Read()
    {
        var links = new List<Link>();
        object game = Field(ModHooks.GetMod("HKMP"), "_gameManager");
        object client = game?.GetType().GetField("NetClient", Instance)?.GetValue(game);
        if (client != null)
        {
            links.Add(Combine("client", Property(client, "UpdateManager"), Field(client, "_fragments")));
        }

        object server = Field(Field(game, "ServerManager"), "_netServer");
        if (Field(server, "_clientsByTransport") is IDictionary connections)
        {
            foreach (DictionaryEntry pair in connections)
            {
                object id = Property(pair.Value, "Id");
                links.Add(Combine($"server:{id}", Property(pair.Value, "UpdateManager"), Property(pair.Key, "Fragments")));
            }
        }

        return links;
    }

    // The update manager counts packets, and the fragment receiver counts the datagrams that reach it; the two
    // count different things, so adding them gives the side's totals.
    private static Link Combine(string name, object updates, object fragments)
    {
        var link = new Link { Name = name };
        if (Property(updates, "AverageRtt") is int rtt) link.Rtt = rtt;
        foreach (object statistics in new[] { Property(updates, "Statistics"), Property(fragments, "Statistics") }.Where(s => s != null))
        {
            foreach (PropertyInfo property in statistics.GetType().GetProperties().Where(p => p.PropertyType == typeof(long)))
            {
                link.Totals.TryGetValue(property.Name, out long total);
                link.Totals[property.Name] = total + (long)property.GetValue(statistics, null);
            }

            if (statistics.GetType().GetProperty("SentBytesByKind")?.GetValue(statistics, null) is IEnumerable<KeyValuePair<string, long>> kinds)
            {
                foreach (KeyValuePair<string, long> kind in kinds)
                {
                    link.SentBytesByKind[kind.Key] = kind.Value;
                }
            }
        }

        return link;
    }

    // Private fields of a base class are only visible from that class, so the search walks up the hierarchy.
    private static object Field(object owner, string name)
    {
        for (Type type = owner?.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, Instance);
            if (field != null) return field.GetValue(owner);
        }

        return null;
    }

    private static object Property(object owner, string name) =>
        owner?.GetType().GetProperty(name, Instance)?.GetValue(owner, null);
}
