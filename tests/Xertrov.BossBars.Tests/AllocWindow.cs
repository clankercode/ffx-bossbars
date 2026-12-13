namespace Xertrov.BossBars.Tests;

/// <summary>Shared measurement for the "allocates nothing" tests (lane testlean3, f4/fix1b).
/// <c>GC.GetAllocatedBytesForCurrentThread</c> is exact for the calling thread, but the runtime itself
/// now and then puts a few KB on a thread (2-8 KB, a different size each time, seen in full runs under
/// load).  That lands in one window; an allocation by the code under test lands in every window.  So the
/// code is measured in up to <see cref="WINDOWS"/> windows and the first clean one wins: noise passes, a
/// real per-call allocation still fails every window.</summary>
public static class AllocWindow {
    public const int WINDOWS = 5;

    /// <summary>Bytes allocated by the body in the first window that allocates none, else by the last window.
    /// <paramref name="prepare"/> runs outside the measured part before each window (fresh state,
    /// warm-up) and returns the body to measure.  Assert on the result outside the window: xUnit's Assert allocates.</summary>
    public static long bytes(Func<Action> prepare) {
        long allocated = -1;
        for (int window = 0; allocated != 0 && window < WINDOWS; window++) {
            Action body = prepare();
            long before = GC.GetAllocatedBytesForCurrentThread();
            body();
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        }
        return allocated;
    }
}
