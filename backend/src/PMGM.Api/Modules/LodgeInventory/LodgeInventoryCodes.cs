namespace PMGM.Api.Modules.LodgeInventory;

public static class LodgeInventoryCodes
{
    public static readonly IReadOnlySet<string> Categories = new HashSet<string>(StringComparer.Ordinal)
        { "regalia", "ritual_objects", "furniture", "books", "equipment", "other" };
    public static readonly IReadOnlySet<string> Conditions = new HashSet<string>(StringComparer.Ordinal)
        { "good", "regular", "deteriorated" };
    public static readonly IReadOnlySet<string> AcquisitionKinds = new HashSet<string>(StringComparer.Ordinal)
        { "purchase", "donation", "initial" };
    public static readonly IReadOnlySet<string> DisposalKinds = new HashSet<string>(StringComparer.Ordinal)
        { "deterioration", "donation", "loss" };

    public const string Active = "active";
    public const string Disposed = "disposed";
    public const string Initial = "initial";
}
