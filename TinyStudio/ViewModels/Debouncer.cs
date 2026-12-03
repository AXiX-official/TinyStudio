using System;
using Avalonia.Threading;

namespace TinyStudio.ViewModels;

internal sealed class Debouncer
{
    private readonly DispatcherTimer _timer;

    private Action? _pending;

    public Debouncer(TimeSpan delay)
    {
        _timer = new DispatcherTimer { Interval = delay };
        _timer.Tick += (_, _) => RunPending();
    }

    public void Run(Action action)
    {
        _pending = action;
        _timer.Stop();
        _timer.Start();
    }

    private void RunPending()
    {
        _timer.Stop();

        var pending = _pending;
        _pending = null;
        pending?.Invoke();
    }
}