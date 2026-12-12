using UAssetAPI;
using UAssetAPI.ExportTypes;
using UAssetAPI.PropertyTypes.Objects;
using UAssetAPI.PropertyTypes.Structs;

/// <summary>
/// The game's own tables store an unset name field (MorphTarget, ConstraintProfile...) as a null
/// value flagged IsZero. The v1 row templates write the null with IsZero=false; UAssetAPI then
/// serialises it as name index 0, and the game reads the first name of the table (in 2026.09.25:
/// "/Game/Meshes/Characters/Alissa/Costumes/costume_alissa_barmaid_chest") instead of None.
/// Marking every null name IsZero restores the game's own encoding.
/// </summary>
public static class EmptyNameFields
{
    /// <summary>Flags IsZero on every null-valued name property of the table rows. Returns how many were fixed.</summary>
    public static int MarkZero(UAsset asset)
    {
        var fixedCount = 0;
        foreach (var export in asset.Exports.OfType<DataTableExport>())
            foreach (var row in export.Table.Data)
                fixedCount += Visit(row);
        return fixedCount;
    }

    static int Visit(PropertyData property)
    {
        switch (property)
        {
            case NamePropertyData name when name.Value == null && !name.IsZero:
                name.IsZero = true;
                return 1;
            case StructPropertyData structure when structure.Value != null:
                return structure.Value.Sum(Visit);
            case ArrayPropertyData array when array.Value != null:
                return array.Value.Sum(Visit);
            default:
                return 0;
        }
    }
}
