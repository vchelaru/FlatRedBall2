// Must run before the Game constructor: SDL picks its video driver there.
FlatRedBall2.Utilities.LinuxVideoDriver.ApplyWaylandFallback();

using var game = new IGB4.Game1();
game.Run();
