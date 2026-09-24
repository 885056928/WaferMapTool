namespace WaferMap.Models;

public sealed record WaferMapMetadata(
    string Device,
    string LotNo,
    string WaferId,
    string FlatZone,
    int? HeaderPass,
    int? HeaderFail,
    int Columns,
    int Rows)
{
    public IReadOnlyDictionary<string, string> AdditionalHeaders { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}
