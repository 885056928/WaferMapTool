using WaferMap.Models;
namespace Main.Presentation;
internal sealed record MapViewState(RotationAngle Rotation, bool InvertX, bool InvertY,
    double Zoom, double CenterX, double CenterY, int Width, int Height);
