using System.Collections.Generic;
using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.PropertyTypes.Objects;
using UAssetAPI.PropertyTypes.Structs;
using UAssetAPI.UnrealTypes;
using Xunit;

public class EmptyNameFieldsTests
{
    static (UAsset asset, NamePropertyData nullName, NamePropertyData setName, NamePropertyData alreadyZero, NamePropertyData inArray) Build()
    {
        var asset = new UAsset(EngineVersion.VER_UE5_4);
        var nullName = new NamePropertyData(FName.DefineDummy(asset, "MorphTarget")) { Value = null, IsZero = false };
        var setName = new NamePropertyData(FName.DefineDummy(asset, "ConstraintProfile")) { Value = FName.DefineDummy(asset, "BoobsBound"), IsZero = false };
        var alreadyZero = new NamePropertyData(FName.DefineDummy(asset, "MorphTarget")) { Value = null, IsZero = true };
        var inArray = new NamePropertyData(FName.DefineDummy(asset, "0")) { Value = null, IsZero = false };
        var slot = new StructPropertyData(FName.DefineDummy(asset, "Head")) { Value = new List<PropertyData> { nullName, setName, alreadyZero } };
        var list = new ArrayPropertyData(FName.DefineDummy(asset, "Names")) { Value = new PropertyData[] { inArray } };
        var row = new StructPropertyData(FName.DefineDummy(asset, "ModOutfit")) { Value = new List<PropertyData> { slot, list } };
        var table = new DataTableExport { Table = new UDataTable { Data = new List<StructPropertyData> { row } } };
        asset.Exports ??= new List<Export>();
        asset.Exports.Add(table);
        return (asset, nullName, setName, alreadyZero, inArray);
    }

    [Fact]
    public void Null_names_in_structs_are_flagged_zero_like_the_game_stores_them()
    {
        var (asset, nullName, _, _, _) = Build();
        Assert.Equal(1, EmptyNameFields.MarkZero(asset));
        Assert.True(nullName.IsZero);
    }

    [Fact]
    public void Names_directly_in_an_array_are_left_alone()
    {
        // Array elements are written without the zero mask: IsZero would not change the output.
        var (asset, _, _, _, inArray) = Build();
        EmptyNameFields.MarkZero(asset);
        Assert.False(inArray.IsZero);
    }

    [Fact]
    public void Set_names_and_already_zero_ones_are_left_alone()
    {
        var (asset, _, setName, alreadyZero, _) = Build();
        EmptyNameFields.MarkZero(asset);
        Assert.False(setName.IsZero);
        Assert.Equal("BoobsBound", setName.Value.ToString());
        Assert.True(alreadyZero.IsZero);
    }

    [Fact]
    public void Running_twice_changes_nothing_the_second_time()
    {
        var (asset, _, _, _, _) = Build();
        EmptyNameFields.MarkZero(asset);
        Assert.Equal(0, EmptyNameFields.MarkZero(asset));
    }
}
