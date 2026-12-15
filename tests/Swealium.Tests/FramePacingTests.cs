using System.Diagnostics;
using Swealium.Platform;
namespace Swealium.Tests;

internal static class FramePacingTests
{
    internal static void Pacer()
    {
        Check(FramePacer.TargetRate(120, 0) == 120, "No limit follows the display");
        Check(FramePacer.TargetRate(120, 30) == 30, "A lower limit wins");
        Check(FramePacer.TargetRate(60, 144) == 60, "A limit above the display has no effect");
        Check(FramePacer.TargetRate(0, 0) == 60 && FramePacer.TargetRate(double.NaN, 0) == 60, "Unknown displays count as 60 Hz");
        Check(FramePacer.UsesVSync(120, 0) && FramePacer.UsesVSync(120, 120), "Vsync paces the full rate");
        Check(!FramePacer.UsesVSync(120, 60) && !FramePacer.UsesVSync(0, 0), "Limits and unknown displays use the timer");

        long second = Stopwatch.Frequency, period = second / 100;
        // Without vsync the waits absorb render time: 100 passes of 3 ms each still take one second.
        var pacer = new FramePacer();
        long now = 0;
        for (int i = 0; i < 100; i++) { now += second * 3 / 1000; now += pacer.Delay(now, 100, vsync: false); }
        Check(Math.Abs(now - second) < period, "The timer does not drift with render time");
        // A long stall starts over instead of rushing through missed frames.
        now += second;
        Check(pacer.Delay(now, 100, vsync: false) == 0, "A late pass does not wait");
        Check(pacer.Delay(now, 100, vsync: false) is var after && after > 0 && after <= period, "The cadence restarts after a stall");

        // When the swap blocks, even at slightly more than the reported rate, the pacer never adds a wait.
        pacer = new FramePacer(); now = 0;
        for (int i = 0; i < 10_000; i++)
        {
            now += second * 10 / 1010;
            Check(pacer.Delay(now, 100, vsync: true) == 0, "A blocking swap sets the pace");
        }
        // When it returns at once, the timer takes over after the frames the driver may queue.
        pacer = new FramePacer(); now = 0;
        for (int i = 0; i < 200; i++) now += pacer.Delay(now, 100, vsync: true);
        Check(now > second * 18 / 10 && now < second * 2, "A swap that does not block falls back to the timer");
    }

    internal static void InsideRun()
    {
        Throws(() => SwealiumApplication.FrameRateLimit = -1);
        Throws(() => SwealiumApplication.FrameRateLimit = .5f);
        Throws(() => SwealiumApplication.FrameRateLimit = float.NaN);
        Check(SwealiumApplication.FrameRateLimit == 0, "Rejected limits change nothing");
        try
        {
            double limited = Rate(20, windows: 2, frames: 10, out _);
            // Only an upper bound is exact: a loaded machine may render slower.
            Check(limited < 22, $"The limit caps the rate, got {limited:0.0}");
            double free = Rate(0, windows: 2, frames: 40, out double display);
            Check(free < display * 1.15, $"Frames do not outrun the {display:0} Hz display, got {free:0.0}");
        }
        finally { SwealiumApplication.FrameRateLimit = 0; }
    }
    private static double Rate(float limit, int windows, int frames, out double display)
    {
        SwealiumApplication.FrameRateLimit = limit;
        double rate = 60, result = 0;
        SwealiumApplication.Run(new() { Width = 96, Height = 64 }, first =>
        {
            for (int i = 1; i < windows; i++) SwealiumApplication.CreateWindow(new() { Width = 64, Height = 64 });
            if (Display.FromWindow(first) is { RefreshRate: > 0 } found) rate = found.RefreshRate;
            int count = 0; long start = 0;
            first.Paint += (_, _) =>
            {
                // The first frames may be queued by the driver; measure after them.
                if (++count == 5) start = Stopwatch.GetTimestamp();
                if (count == 5 + frames) { result = frames / Stopwatch.GetElapsedTime(start).TotalSeconds; SwealiumApplication.Exit(); }
            };
        });
        display = rate;
        return result;
    }
    private static void Throws(Action action)
    {
        try { action(); } catch (ArgumentOutOfRangeException) { return; }
        throw new InvalidOperationException("Expected ArgumentOutOfRangeException");
    }
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
