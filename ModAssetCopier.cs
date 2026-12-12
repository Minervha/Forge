/// <summary>
/// Copies a mod's <c>WildLifeC/</c> tree into the staging folder without letting it overwrite the
/// DataTables the forge has just written. Those tables hold every mod's rows: a mod shipping its own
/// copy (typically a pak unpacked from a .wlmm import) used to replace them, and every other mod's
/// outfits, hairstyles or tattoos vanished from the game. Only tables that received mod rows are
/// protected; the mod's own rows still reach them through its .txt rules, only its raw copy is left out.
/// </summary>
public static class ModAssetCopier
{
    /// <summary>
    /// Row tables that received rows from at least one mod in this run, by mod variant. A table no mod
    /// added rows to is left open: a single mod replacing it wholesale hurts no other mod and keeps
    /// working as it did before this protection. Passthrough tables (DT_GFur, DT_SandboxProps) never
    /// appear here.
    /// </summary>
    public static HashSet<string> TablesWithModRows(IEnumerable<ModData> mods)
    {
        var tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var mod in mods)
        {
            switch (mod.Variant)
            {
                case ModVariant.Add:
                    tables.Add("DT_ClothesOutfit");
                    tables.Add("DT_GameCharacterOutfits");
                    break;
                case ModVariant.Port:
                case ModVariant.OutfitSet:
                    tables.Add("DT_GameCharacterOutfits");
                    break;
                case ModVariant.CharacterCustomization:
                    tables.Add("DT_GameCharacterCustomization");
                    break;
                case ModVariant.Tattoo:
                    tables.Add("DT_Tattoo");
                    break;
                case ModVariant.Character:
                    tables.Add(CharacterInjector.StaticDt);
                    tables.Add(CharacterInjector.SandboxDt);
                    tables.Add("DT_GameCharacterOutfits");
                    break;
            }
        }
        return tables;
    }

    /// <summary>
    /// Staging-relative paths ("WildLifeC/Content/...", forward slashes) of the tables in
    /// <paramref name="tablesWithModRows"/> that the forge wrote. A table the forge did not write stays
    /// open to mods, as before.
    /// </summary>
    public static HashSet<string> CollectProtected(string stagingDir, IReadOnlySet<string> tablesWithModRows)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var dtRoot = Path.Combine(stagingDir, "WildLifeC", "Content", "DataTables");
        if (!Directory.Exists(dtRoot)) return result;
        foreach (var file in Directory.EnumerateFiles(dtRoot, "*", SearchOption.AllDirectories))
        {
            if (!tablesWithModRows.Contains(Path.GetFileNameWithoutExtension(file))) continue;
            result.Add(Path.GetRelativePath(stagingDir, file).Replace('\\', '/'));
        }
        return result;
    }

    /// <summary>
    /// Copies <paramref name="modWildLifeC"/> (a mod's "WildLifeC" folder) into
    /// <c>stagingDir/WildLifeC</c>. Later mods still overwrite earlier ones, as before.
    /// Returns the staging-relative paths that were left out because they are protected.
    /// </summary>
    public static List<string> Copy(string modWildLifeC, string stagingDir, IReadOnlySet<string> protectedPaths)
    {
        var skipped = new List<string>();
        CopyDir(modWildLifeC, Path.Combine(stagingDir, "WildLifeC"), "WildLifeC", protectedPaths, skipped);
        return skipped;
    }

    static void CopyDir(string src, string dest, string rel, IReadOnlySet<string> protectedPaths, List<string> skipped)
    {
        Directory.CreateDirectory(dest);
        foreach (var file in Directory.GetFiles(src))
        {
            var name = Path.GetFileName(file);
            var relPath = rel + "/" + name;
            if (protectedPaths.Contains(relPath))
            {
                skipped.Add(relPath);
                continue;
            }
            File.Copy(file, Path.Combine(dest, name), true);
        }
        foreach (var dir in Directory.GetDirectories(src))
        {
            var name = Path.GetFileName(dir);
            CopyDir(dir, Path.Combine(dest, name), rel + "/" + name, protectedPaths, skipped);
        }
    }
}
