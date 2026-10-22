namespace WaferMap.Models;

/// <summary>模拟挑料的一次节拍；移动经过芯片时不执行挑料。</summary>
public readonly record struct PickingStep(int CellIndex, bool IsPick);
