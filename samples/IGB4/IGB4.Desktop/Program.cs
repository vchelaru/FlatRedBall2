using IGB4.Diagnostics;

// Must run before the Game constructor: SDL picks its video driver there.
FlatRedBall2.Utilities.LinuxVideoDriver.ApplyWaylandFallback();

// --diag=gumctor times Gum construction for a ball pop, writes the JSON next to the exe, and exits.
Action<string>? gumConstructionReport = null;
if (args.Any(GumConstructionBenchmark.IsRequested))
{
    gumConstructionReport = json =>
    {
        var path = Path.Combine(AppContext.BaseDirectory, "gum-construction.json");
        File.WriteAllText(path, json);
        Console.WriteLine(GumConstructionBenchmark.LinePrefix + json);
        Console.WriteLine($"Written to {path}");
    };
}

// --diag=popframe auto-plays and prints one "[igb4-popframe] {json}" line.
Action<string>? popFrameReport = args.Any(PopFrameProbe.IsRequested) ? Console.WriteLine : null;

// --diag=framestats auto-plays and prints a "[igb4-framestats] {json}" line every 300 frames.
Action<string>? frameStatsReport = args.Any(FrameStatsProbe.IsRequested) ? Console.WriteLine : null;

using var game = new IGB4.Game1(gumConstructionReport, popFrameReport, frameStatsReport);
game.Run();
