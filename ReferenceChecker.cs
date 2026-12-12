using System.Text.RegularExpressions;
using UAssetAPI;
using UAssetAPI.UnrealTypes;
using UAssetAPI.Unversioned;

/// <summary>
/// Finds the /Game/ packages a mod refers to but neither ships nor finds in the game: an icon, mesh,
/// skeleton or material that will be missing in game (empty icon slot, default material, mesh that
/// does not load). Two sources: the package imports of every .uasset in the mod's WildLifeC/ tree,
/// and the /Game/ paths written in its .txt rules. Meant for the creator before publishing, never for
/// every pak build: it reads every asset header (about 0.1 s per mod).
/// </summary>
public static class ReferenceChecker
{
    public sealed record MissingRef(string Package, string From);

    public sealed record Result(int AssetsRead, List<string> Unreadable, List<MissingRef> Missing);

    // A /Game/ path ends at whitespace, a quote or a comma (some rule lines list several paths).
    static readonly Regex GamePath = new(@"/Game/[^\s"",]+", RegexOptions.Compiled);

    /// <summary>"/Game/A/B.B" or "/Game/A/B" → "/Game/A/B" (the package, without the object name).</summary>
    public static string PackageOf(string path)
    {
        var lastSlash = path.LastIndexOf('/');
        var dot = path.IndexOf('.', lastSlash + 1);
        return dot >= 0 ? path[..dot] : path;
    }

    /// <summary>Distinct /Game/ packages named in a rule file's text.</summary>
    public static IEnumerable<string> PackagesInRules(string text) =>
        GamePath.Matches(text).Select(m => PackageOf(m.Value)).Distinct(StringComparer.OrdinalIgnoreCase);

    /// <summary>"/Game/A/B" → "WildLifeC/Content/A/B" (no extension).</summary>
    public static string ContentPathOf(string package) => "WildLifeC/Content/" + package["/Game/".Length..];

    /// <summary>
    /// True when <paramref name="package"/> exists as a .uasset or .umap in one of the file sets
    /// (paths like "WildLifeC/Content/...", compared without regard to case).
    /// </summary>
    public static bool Exists(string package, params ISet<string>[] fileSets)
    {
        var basePath = ContentPathOf(package);
        return fileSets.Any(s => s.Contains(basePath + ".uasset") || s.Contains(basePath + ".umap"));
    }

    /// <summary>
    /// Checks one mod folder (the one holding its .txt rules and WildLifeC/). <paramref name="gameFiles"/>
    /// holds the game's file paths as `repak list` prints them. A .uasset that cannot be read is listed
    /// in Unreadable and never counted as missing.
    /// </summary>
    public static Result Check(string modDir, Usmap? mappings, ISet<string> gameFiles)
    {
        var modFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var wlc = Path.Combine(modDir, "WildLifeC");
        if (Directory.Exists(wlc))
            foreach (var f in Directory.EnumerateFiles(wlc, "*", SearchOption.AllDirectories))
                modFiles.Add(Path.GetRelativePath(modDir, f).Replace('\\', '/'));

        var refs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // package → where it was seen first
        var unreadable = new List<string>();
        var assetsRead = 0;
        foreach (var rel in modFiles.Where(f => f.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var asset = new UAsset(Path.Combine(modDir, rel), EngineVersion.VER_UE5_4, mappings,
                    CustomSerializationFlags.SkipParsingExports);
                assetsRead++;
                foreach (var import in asset.Imports)
                {
                    if (import.ClassName?.Value?.Value != "Package") continue;
                    // ToString() puts back the instance number UE splits off a trailing "_N"
                    // ("/Game/M/MI_Skin_2" is stored as "/Game/M/MI_Skin" + 3); .Value alone drops it.
                    var name = import.ObjectName?.ToString();
                    if (name != null && name.StartsWith("/Game/", StringComparison.Ordinal)) refs.TryAdd(name, rel);
                }
            }
            catch (Exception ex)
            {
                unreadable.Add($"{rel}: {ex.GetType().Name}");
            }
        }

        // Same rule files as the forge (ModDirResolver): every root .txt, then AutoMod/*.txt (.wlmm layout).
        var ruleFiles = Directory.EnumerateFiles(modDir, "*.txt").OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
        var autoMod = Path.Combine(modDir, "AutoMod");
        if (Directory.Exists(autoMod))
            ruleFiles.AddRange(Directory.EnumerateFiles(autoMod, "*.txt").OrderBy(f => f, StringComparer.OrdinalIgnoreCase));
        foreach (var txt in ruleFiles)
        {
            string text;
            try { text = File.ReadAllText(txt); }
            catch (Exception ex) { unreadable.Add($"{Path.GetFileName(txt)}: {ex.GetType().Name}"); continue; }
            foreach (var package in PackagesInRules(text))
                refs.TryAdd(package, Path.GetFileName(txt));
        }

        var missing = refs
            .Where(r => !Exists(r.Key, modFiles, gameFiles))
            .Select(r => new MissingRef(r.Key, r.Value))
            .OrderBy(m => m.Package, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new Result(assetsRead, unreadable, missing);
    }
}
