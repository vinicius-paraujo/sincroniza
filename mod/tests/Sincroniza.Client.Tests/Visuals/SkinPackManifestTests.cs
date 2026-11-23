using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Sincroniza.Core.Visuals;
using Xunit;

namespace Sincroniza.Client.Tests.Visuals;

public class SkinPackManifestTests
{
    [Fact]
    public void A_manifest_written_by_the_pack_script_is_read_and_accepted()
    {
        // The pack script writes this layout with PowerShell's ConvertTo-Json.
        const string json = "{\n    \"id\":  13,\n    \"name\":  {\n                 \"en\":  \"Chara\"\n             },\n"
            + "    \"author\":  \"the dog next door\",\n    \"source\":  \"https://discordapp.com/channels/1/2/3\",\n    \"via\":  \"HKSkins\"\n}";
        SkinManifest manifest = JsonConvert.DeserializeObject<SkinManifest>(json);
        Assert.Null(manifest.Problem());
        Assert.Equal(13, manifest.Id);
        Assert.Equal("Chara", manifest.NameIn("pt-BR"));
        Assert.True(manifest.PublishedOnDiscord);
    }

    [Fact]
    public void Every_skin_of_the_pack_definition_is_valid_and_keeps_its_own_id()
    {
        var pack = JObject.Parse(File.ReadAllText(PackDefinition()));
        var retired = new HashSet<int>(pack["retired"].Values<int>());
        var ids = new HashSet<int>();
        foreach (JToken skin in pack["skins"])
        {
            SkinManifest manifest = skin.ToObject<SkinManifest>();
            Assert.Null(manifest.Problem());
            Assert.True(ids.Add(manifest.Id), $"Id {manifest.Id} is used twice.");
            Assert.DoesNotContain(manifest.Id, retired);
            Assert.False(string.IsNullOrWhiteSpace((string)skin["folder"]));
        }
        Assert.Equal(ids.Count, pack["skins"].Select(skin => (string)skin["folder"]).Distinct().Count());
    }

    private static string PackDefinition()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            string path = Path.Combine(folder.FullName, "skins", "pack.json");
            if (File.Exists(path)) return path;
        }
        throw new FileNotFoundException("skins/pack.json was not found above the test folder.");
    }
}
