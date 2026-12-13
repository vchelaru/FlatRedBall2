using FlatRedBall2.Diagnostics;

namespace Mahjong.Diagnostics;

/// <summary><c>using var _ = profiler.Phase("name");</c> times the rest of the scope as a startup phase (a no-op unless profiling).</summary>
public static class StartupPhase
{
    public static Scope Phase(this StartupProfiler profiler, string name)
    {
        profiler.BeginPhase(name);
        return new Scope(profiler);
    }

    public readonly struct Scope(StartupProfiler profiler) : IDisposable
    {
        public void Dispose() => profiler.EndPhase();
    }
}
