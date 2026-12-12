using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

public class ModAssetCopierTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "mac_" + Guid.NewGuid().ToString("N"));
    string Staging => Path.Combine(root, "staging");
    string ModWlc => Path.Combine(root, "mod", "WildLifeC");

    public void Dispose() { try { Directory.Delete(root, true); } catch { } }

    // Every row table received mod rows: the usual case with outfit, hair and tattoo mods installed.
    static readonly IReadOnlySet<string> AllRowTables = ModAssetCopier.TablesWithModRows(new[]
    {
        new ModData { Variant = ModVariant.Add },
        new ModData { Variant = ModVariant.CharacterCustomization },
        new ModData { Variant = ModVariant.Tattoo },
        new ModData { Variant = ModVariant.Character },
    });

    static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    string StagingFile(string rel) => Path.Combine(Staging, rel.Replace('/', Path.DirectorySeparatorChar));
    string ModFile(string rel) => Path.Combine(ModWlc, rel.Replace('/', Path.DirectorySeparatorChar));

    [Fact]
    public void Generated_row_tables_are_protected_and_kept()
    {
        Write(StagingFile("WildLifeC/Content/DataTables/DT_ClothesOutfit.uasset"), "forge");
        Write(StagingFile("WildLifeC/Content/DataTables/DT_ClothesOutfit.uexp"), "forge");
        Write(ModFile("Content/DataTables/DT_ClothesOutfit.uasset"), "mod");
        Write(ModFile("Content/DataTables/DT_ClothesOutfit.uexp"), "mod");

        var skipped = ModAssetCopier.Copy(ModWlc, Staging, ModAssetCopier.CollectProtected(Staging, AllRowTables));

        Assert.Equal("forge", File.ReadAllText(StagingFile("WildLifeC/Content/DataTables/DT_ClothesOutfit.uasset")));
        Assert.Equal("forge", File.ReadAllText(StagingFile("WildLifeC/Content/DataTables/DT_ClothesOutfit.uexp")));
        Assert.Equal(2, skipped.Count);
    }

    [Fact]
    public void Ordinary_assets_are_copied_and_later_mods_still_win()
    {
        Write(StagingFile("WildLifeC/Content/Meshes/Shared.uasset"), "earlier mod");
        Write(ModFile("Content/Meshes/Shared.uasset"), "this mod");
        Write(ModFile("Content/Meshes/New.uasset"), "new");

        var skipped = ModAssetCopier.Copy(ModWlc, Staging, ModAssetCopier.CollectProtected(Staging, AllRowTables));

        Assert.Empty(skipped);
        Assert.Equal("this mod", File.ReadAllText(StagingFile("WildLifeC/Content/Meshes/Shared.uasset")));
        Assert.Equal("new", File.ReadAllText(StagingFile("WildLifeC/Content/Meshes/New.uasset")));
    }

    [Fact]
    public void Passthrough_tables_stay_replaceable_by_a_mod()
    {
        Write(StagingFile("WildLifeC/Content/DataTables/DT_GFur.uasset"), "forge");
        Write(ModFile("Content/DataTables/DT_GFur.uasset"), "mod");

        var skipped = ModAssetCopier.Copy(ModWlc, Staging, ModAssetCopier.CollectProtected(Staging, AllRowTables));

        Assert.Empty(skipped);
        Assert.Equal("mod", File.ReadAllText(StagingFile("WildLifeC/Content/DataTables/DT_GFur.uasset")));
    }

    [Fact]
    public void A_row_table_the_forge_did_not_write_is_not_protected()
    {
        // Character tables are only written when a character mod succeeds.
        Write(ModFile("Content/DataTables/NPC/DT_NPCStaticData.uasset"), "mod");

        var skipped = ModAssetCopier.Copy(ModWlc, Staging, ModAssetCopier.CollectProtected(Staging, AllRowTables));

        Assert.Empty(skipped);
        Assert.Equal("mod", File.ReadAllText(StagingFile("WildLifeC/Content/DataTables/NPC/DT_NPCStaticData.uasset")));
    }

    [Fact]
    public void Protection_ignores_letter_case_of_the_mod_paths()
    {
        Write(StagingFile("WildLifeC/Content/DataTables/NPC/DT_GameCharacterOutfits.uasset"), "forge");
        Write(ModFile("content/datatables/npc/dt_gamecharacteroutfits.uasset"), "mod");

        var skipped = ModAssetCopier.Copy(ModWlc, Staging, ModAssetCopier.CollectProtected(Staging, AllRowTables));

        Assert.Single(skipped);
        Assert.Equal("forge", File.ReadAllText(StagingFile("WildLifeC/Content/DataTables/NPC/DT_GameCharacterOutfits.uasset")));
    }

    [Fact]
    public void Same_named_table_outside_DataTables_is_not_protected()
    {
        Write(StagingFile("WildLifeC/Content/DataTables/DT_Tattoo.uasset"), "forge");
        Write(ModFile("Content/Other/DT_Tattoo.uasset"), "mod");

        var skipped = ModAssetCopier.Copy(ModWlc, Staging, ModAssetCopier.CollectProtected(Staging, AllRowTables));

        Assert.Empty(skipped);
        Assert.Equal("mod", File.ReadAllText(StagingFile("WildLifeC/Content/Other/DT_Tattoo.uasset")));
    }

    [Fact]
    public void A_table_no_mod_added_rows_to_stays_replaceable()
    {
        // Only outfit mods this run: DT_Tattoo was written untouched from the base game, so a mod
        // replacing it wholesale hurts nobody and must keep working as before.
        var withRows = ModAssetCopier.TablesWithModRows(new[] { new ModData { Variant = ModVariant.Add } });
        Write(StagingFile("WildLifeC/Content/DataTables/DT_Tattoo.uasset"), "base");
        Write(StagingFile("WildLifeC/Content/DataTables/DT_ClothesOutfit.uasset"), "forge");
        Write(ModFile("Content/DataTables/DT_Tattoo.uasset"), "mod");
        Write(ModFile("Content/DataTables/DT_ClothesOutfit.uasset"), "mod");

        var skipped = ModAssetCopier.Copy(ModWlc, Staging, ModAssetCopier.CollectProtected(Staging, withRows));

        Assert.Equal(new[] { "WildLifeC/Content/DataTables/DT_ClothesOutfit.uasset" }, skipped);
        Assert.Equal("mod", File.ReadAllText(StagingFile("WildLifeC/Content/DataTables/DT_Tattoo.uasset")));
        Assert.Equal("forge", File.ReadAllText(StagingFile("WildLifeC/Content/DataTables/DT_ClothesOutfit.uasset")));
    }

    [Fact]
    public void No_mod_rows_at_all_means_nothing_is_protected()
    {
        Write(StagingFile("WildLifeC/Content/DataTables/DT_ClothesOutfit.uasset"), "base");
        Write(ModFile("Content/DataTables/DT_ClothesOutfit.uasset"), "mod");

        var none = ModAssetCopier.TablesWithModRows(Array.Empty<ModData>());
        var skipped = ModAssetCopier.Copy(ModWlc, Staging, ModAssetCopier.CollectProtected(Staging, none));

        Assert.Empty(skipped);
        Assert.Equal("mod", File.ReadAllText(StagingFile("WildLifeC/Content/DataTables/DT_ClothesOutfit.uasset")));
    }

    [Theory]
    [InlineData(ModVariant.Add, "DT_ClothesOutfit")]
    [InlineData(ModVariant.Add, "DT_GameCharacterOutfits")]
    [InlineData(ModVariant.Port, "DT_GameCharacterOutfits")]
    [InlineData(ModVariant.OutfitSet, "DT_GameCharacterOutfits")]
    [InlineData(ModVariant.CharacterCustomization, "DT_GameCharacterCustomization")]
    [InlineData(ModVariant.Tattoo, "DT_Tattoo")]
    [InlineData(ModVariant.Character, "DT_NPCStaticData")]
    [InlineData(ModVariant.Character, "DT_NPCData_Sandbox")]
    public void Each_variant_marks_the_tables_it_adds_rows_to(ModVariant variant, string table)
    {
        Assert.Contains(table, ModAssetCopier.TablesWithModRows(new[] { new ModData { Variant = variant } }));
    }

    [Fact]
    public void Passthrough_tables_are_never_marked()
    {
        var all = ModAssetCopier.TablesWithModRows(Enum.GetValues<ModVariant>().Select(v => new ModData { Variant = v }));
        Assert.DoesNotContain("DT_GFur", all);
        Assert.DoesNotContain("DT_SandboxProps", all);
    }
}
