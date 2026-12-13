// Must run before the Game constructor: SDL picks its video driver there.
FlatRedBall2.Utilities.LinuxVideoDriver.ApplyWaylandFallback();

// --mjdiag runs the timing script and prints one "[mahjong-diag] {json}" line.
using var game = args.Any(Mahjong.Diagnostics.PerfScript.IsRequested)
    ? new Mahjong.Game1(System.Console.WriteLine, args.First(Mahjong.Diagnostics.PerfScript.IsRequested))
    : new Mahjong.Game1();
game.Run();
