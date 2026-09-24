using WaferMap.Models;
namespace Main.Presentation;
internal sealed record CellHoverInfo(int? CellIndex, int X, int Y, int DisplayX, int DisplayY,
    string Symbol, BinCategory Category, string DisplayName, bool IncludeInStatistics, string ProfileName);
