using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

public class ReferenceCheckerTests : IDisposable
{
    readonly string root = Path.Combine(Path.GetTempPath(), "rc_" + Guid.NewGuid().ToString("N"));
    public void Dispose() { try { Directory.Delete(root, true); } catch { } }

    static HashSet<string> Set(params string[] items) => new(items, StringComparer.OrdinalIgnoreCase);

    [Theory]
    [InlineData("/Game/Meshes/Maya/Outfit.Outfit", "/Game/Meshes/Maya/Outfit")]
    [InlineData("/Game/Meshes/Maya/Outfit", "/Game/Meshes/Maya/Outfit")]
    [InlineData("/Game/Textures/UI/T_Icon.T_Icon", "/Game/Textures/UI/T_Icon")]
    public void PackageOf_drops_the_object_name(string path, string package) =>
        Assert.Equal(package, ReferenceChecker.PackageOf(path));

    [Fact]
    public void Rule_lines_listing_several_paths_are_split_at_commas()
    {
        var text = "[NAMEMAP]: /Game/Meshes/A,A,/Game/Textures/UI/T_A,T_A\n[HEAD_MESH_PATH]: /Game/Meshes/B\n[CHEST_MESH_PATH]: None";
        Assert.Equal(new[] { "/Game/Meshes/A", "/Game/Textures/UI/T_A", "/Game/Meshes/B" }, ReferenceChecker.PackagesInRules(text));
    }

    [Fact]
    public void Same_package_named_twice_is_listed_once_whatever_the_case()
    {
        var text = "[A]: /Game/Meshes/X\n[B]: /Game/meshes/x";
        Assert.Single(ReferenceChecker.PackagesInRules(text));
    }

    [Fact]
    public void A_package_exists_as_uasset_or_umap_in_any_set_ignoring_case()
    {
        var mod = Set("WildLifeC/Content/Meshes/A.uasset");
        var game = Set("WildLifeC/Content/Maps/Level.umap");
        Assert.True(ReferenceChecker.Exists("/Game/meshes/a", mod, game));
        Assert.True(ReferenceChecker.Exists("/Game/Maps/Level", mod, game));
        Assert.False(ReferenceChecker.Exists("/Game/Meshes/B", mod, game));
        Assert.False(ReferenceChecker.Exists("/Game/Meshes/A_Other", mod, game));
    }

    [Fact]
    public void Check_reports_rule_paths_found_neither_in_the_mod_nor_in_the_game()
    {
        Directory.CreateDirectory(Path.Combine(root, "WildLifeC", "Content", "Meshes"));
        File.WriteAllText(Path.Combine(root, "WildLifeC", "Content", "Meshes", "Mine.uexp"), "");
        File.WriteAllText(Path.Combine(root, "Maya_Test.txt"),
            "[HEAD_MESH_PATH]: /Game/Meshes/Mine\n" +          // only a .uexp shipped: not a package → missing
            "[HEAD_ICON_PATH]: /Game/Textures/UI/T_Game\n" +   // in the game
            "[CHEST_ICON_PATH]: /Game/Textures/UI/T_Gone\n" +  // nowhere
            "[CHEST_MESH_PATH]: None\n");
        var game = Set("WildLifeC/Content/Textures/UI/T_Game.uasset");

        var result = ReferenceChecker.Check(root, null, game);

        Assert.Equal(0, result.AssetsRead);
        Assert.Empty(result.Unreadable);
        Assert.Equal(new[] { "/Game/Meshes/Mine", "/Game/Textures/UI/T_Gone" }, result.Missing.Select(m => m.Package));
        Assert.All(result.Missing, m => Assert.Equal("Maya_Test.txt", m.From));
    }

    [Fact]
    public void An_unreadable_asset_is_reported_apart_and_never_counted_as_missing()
    {
        var dir = Path.Combine(root, "WildLifeC", "Content", "Meshes");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Broken.uasset"), "not an unreal package");

        var result = ReferenceChecker.Check(root, null, Set());

        Assert.Equal(0, result.AssetsRead);
        Assert.Single(result.Unreadable);
        Assert.StartsWith("WildLifeC/Content/Meshes/Broken.uasset", result.Unreadable[0]);
        Assert.Empty(result.Missing);
    }

    [Fact]
    public void Rules_in_the_AutoMod_folder_are_checked_like_the_forge_reads_them()
    {
        Directory.CreateDirectory(Path.Combine(root, "AutoMod"));
        File.WriteAllText(Path.Combine(root, "AutoMod", "Maya_Wlmm.txt"), "[HEAD_ICON_PATH]: /Game/Textures/UI/T_FromWlmm\n");

        var result = ReferenceChecker.Check(root, null, Set());

        var missing = Assert.Single(result.Missing);
        Assert.Equal("/Game/Textures/UI/T_FromWlmm", missing.Package);
        Assert.Equal("Maya_Wlmm.txt", missing.From);
    }
}
