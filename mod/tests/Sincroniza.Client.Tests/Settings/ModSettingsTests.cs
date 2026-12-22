using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Sincroniza.Core.Visuals;
using Xunit;

namespace Sincroniza.Client.Tests.Settings;

public sealed class ModSettingsTests
{
    private static readonly ModSettings Defaults = new ModSettings();

    // A new setting is covered as soon as it is declared, so one left out of the loading fails here.
    // The number of an older file is turned into a skin and cleared, which has a test of its own.
    public static IEnumerable<object[]> StoredSettings() => typeof(ModSettings).GetProperties()
        .Where(property => property.GetCustomAttribute<JsonIgnoreAttribute>() == null
            && property.Name != nameof(ModSettings.Selected))
        .Select(property => new object[] { property.Name });

    [Theory]
    [MemberData(nameof(StoredSettings))]
    public void LoadingKeepsEveryStoredSetting(string name)
    {
        PropertyInfo property = typeof(ModSettings).GetProperty(name);
        object changed = property.PropertyType == typeof(bool)
            ? !(bool)property.GetValue(Defaults)
            : Convert.ChangeType(7, property.PropertyType);
        var saved = new ModSettings();
        property.SetValue(saved, changed);

        var loaded = new ModSettings();
        loaded.Load(JsonConvert.DeserializeObject<ModSettings>(JsonConvert.SerializeObject(saved)));

        Assert.Equal(changed, property.GetValue(loaded));
    }

    [Fact]
    public void TheChosenHudSurvivesReopeningTheGame()
    {
        var hud = new SkinChoice(201, 1);

        var loaded = new ModSettings();
        loaded.Load(new ModSettings { Hud = hud });

        Assert.Equal(hud, loaded.Hud);
    }

    [Fact]
    public void WithoutASettingsFileTheDefaultsApply()
    {
        var loaded = new ModSettings();
        loaded.Load(null);

        Assert.True(loaded.SkinsEnabled);
        Assert.True(loaded.Choice.IsDefault);
        Assert.True(loaded.Hud.IsDefault);
    }

    [Fact]
    public void AnOlderSkinNumberIsCarriedOverOnce()
    {
        var loaded = new ModSettings();
        loaded.Load(new ModSettings { Selected = 1 });

        Assert.Equal(LegacySkinNumber.ToChoice(1), loaded.Choice);
        Assert.Equal(0, loaded.Selected);
    }
}
