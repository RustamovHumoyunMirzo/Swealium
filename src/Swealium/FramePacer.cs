using System.Diagnostics;
namespace Swealium;

/// <summary>
/// Decides how long the event loop waits after a pass, so frames follow the display's refresh rate. With vsync the
/// buffer swap does the waiting and this only steps in when the swap returns without blocking (occluded windows,
/// drivers that force vsync off); without vsync it keeps a fixed cadence that does not drift with render time.
/// </summary>
internal sealed class FramePacer
{
    /// <summary>Used when the display does not report a refresh rate, and for passes that present nothing.</summary>
    internal const double FallbackRate = 60;
    // Displays report rounded rates (119.88 as 120 or 119): under vsync the clock runs slightly faster than the
    // reported rate, so the swap always sets the pace and the two never beat against each other.
    private const double VSyncTolerance = 0.97;
    // Frames the driver may queue before a swap starts to block.
    private const int VSyncSlack = 2;
    private long next;
    private bool started;

    /// <summary>The rate to aim for: the display's, or the limit when that is lower.</summary>
    internal static double TargetRate(double displayRate, double limit)
    {
        double rate = double.IsFinite(displayRate) && displayRate > 0 ? displayRate : FallbackRate;
        return limit > 0 ? Math.Min(rate, limit) : rate;
    }
    /// <summary>Whether vsync alone produces the target rate (a lower limit needs the timer instead).</summary>
    internal static bool UsesVSync(double displayRate, double limit) =>
        double.IsFinite(displayRate) && displayRate > 0 && (limit <= 0 || limit >= displayRate);

    /// <summary>Ticks to wait after a pass that ended at <paramref name="now"/> (both in Stopwatch ticks).</summary>
    internal long Delay(long now, double rate, bool vsync)
    {
        double period = Stopwatch.Frequency / rate;
        long step = (long)(vsync ? period * VSyncTolerance : period);
        if (!started) { started = true; next = now; }
        next += step;
        // A late pass starts a new cadence; rushing to catch up would make uneven frames.
        if (next < now) next = now;
        long ahead = next - now - (vsync ? VSyncSlack * step : 0);
        return Math.Max(0, ahead);
    }
}
