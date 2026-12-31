using System.IO;
using System.Linq;
using System.Reflection;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Removes a skin or a HUD from the catalog in use and its files from the cache, as if the site had published it
/// after this copy read the catalog. The catalog saved on disk is not touched.
/// </summary>
public sealed class UnlistSkinStep : IStep
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private readonly SkinChoice _visual;
    public UnlistSkinStep(SkinChoice visual) => _visual = visual;
    public string Description => $"take {_visual} out of the catalog in use";
    public void Start() { }
    public StepResult Poll()
    {
        VisualDriver client = Object.FindObjectOfType<VisualDriver>();
        if (client == null) return StepResult.Waiting("waiting for the visuals client");
        object library = typeof(VisualDriver).GetProperty("Library", Members).GetValue(client, null);
        if (!(bool)library.GetType().GetProperty("Answered", Members).GetValue(library, null)) return StepResult.Waiting("waiting for the site's catalog");
        PropertyInfo state = library.GetType().GetProperty("State", Members);
        var current = (CatalogState)state.GetValue(library, null);
        CatalogVariant variant = current.All.Find(_visual);
        if (variant == null) return StepResult.Failed($"the catalog does not list {_visual}");
        string folder = Path.Combine(Path.Combine(Path.GetDirectoryName(typeof(VisualDriver).Assembly.Location), VisualComposition.CacheFolderName), "files");
        foreach (CatalogFile file in variant.Files) File.Delete(Path.Combine(folder, file.Sha256 + ".png"));
        var older = new CatalogState(new SkinCatalog
        {
            Revision = current.All.Revision,
            Skins = current.All.Skins.Where(skin => skin.Id != _visual.Skin).ToList(),
        }, current.Online);
        state.GetSetMethod(true).Invoke(library, new object[] { older });
        client.Sheets.Catalog = older.Catalog;
        ((VisualSheets)library.GetType().GetProperty("HudSheets", Members).GetValue(library, null)).Catalog = older.Huds;
        return StepResult.Succeeded($"{variant.Files.Count()} files removed");
    }
}
