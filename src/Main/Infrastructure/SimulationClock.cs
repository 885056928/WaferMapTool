using System.Diagnostics;
using System.Windows.Threading;

namespace Main.Infrastructure;

/// <summary>挑料和路径模拟共用的 UI 节拍：累计运行时间不包含暂停，回调对齐下一步到期时刻。</summary>
internal sealed class SimulationClock : IDisposable
{
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render);
    private readonly Stopwatch _runningTime = new();
    private readonly Action<TimeSpan> _advance;
    private TimeSpan _interval;

    public SimulationClock(Action<TimeSpan> advance)
    {
        _advance = advance; _timer.Tick += OnTick;
    }
    public void Start(int intervalMilliseconds)
    {
        _interval = TimeSpan.FromMilliseconds(intervalMilliseconds);
        _timer.Interval = _interval; _runningTime.Restart(); _timer.Start();
    }
    public void Pause() { _runningTime.Stop(); _timer.Stop(); }
    public void Resume() { _runningTime.Start(); ScheduleNextTick(); _timer.Start(); }
    private void OnTick(object? sender, EventArgs e)
    {
        // 调用方在自己的业务边界处理异常；完成或失败时会停止时钟，不能再次启动它。
        _advance(_runningTime.Elapsed);
        if (_runningTime.IsRunning) ScheduleNextTick();
    }
    private void ScheduleNextTick()
    {
        var remaining = _interval.Ticks - _runningTime.Elapsed.Ticks % _interval.Ticks;
        _timer.Interval = TimeSpan.FromTicks(remaining);
    }
    public void Dispose() { Pause(); _timer.Tick -= OnTick; }
}
