using System.Windows.Input;

namespace WaferMap.Interaction;

public enum WaferMapPointerAction
{
    None,
    Pan,
    BoxSelect,
    FitToView
}

public static class WaferMapPointerGesture
{
    public static WaferMapPointerAction GetStartAction(
        MouseButton button,
        int clickCount,
        bool controlPressed)
    {
        // Ctrl 连续点击属于多点增选，不能因双击计数而改为适应窗口。
        if (button == MouseButton.Left && clickCount >= 2 && !controlPressed)
        {
            return WaferMapPointerAction.FitToView;
        }

        if (button == MouseButton.Left && controlPressed)
        {
            return WaferMapPointerAction.BoxSelect;
        }

        return button == MouseButton.Left || button == MouseButton.Middle
            ? WaferMapPointerAction.Pan
            : WaferMapPointerAction.None;
    }

    public static bool IsClick(
        double startX,
        double startY,
        double endX,
        double endY,
        double threshold)
    {
        var deltaX = endX - startX;
        var deltaY = endY - startY;
        return deltaX * deltaX + deltaY * deltaY <= threshold * threshold;
    }
}
