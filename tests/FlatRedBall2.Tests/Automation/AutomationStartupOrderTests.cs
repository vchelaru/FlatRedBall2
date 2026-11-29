using System.IO;
using FlatRedBall2.Utilities;
using RenderingLibrary;
using Shouldly;
using Xunit;

namespace FlatRedBall2.Tests.Automation;

/// <summary>
/// Automation mode has to be in place before the first screen's <c>CustomInitialize</c>, whichever
/// side of <c>Initialize</c> the game enables it on. In <see cref="GraphicsDeviceCollection"/>
/// because <c>Initialize</c> needs a real <c>Game</c>.
/// </summary>
[Collection(GraphicsDeviceCollection.Name)]
public class AutomationStartupOrderTests
{
    private readonly GraphicsDeviceFixture _fixture;

    public AutomationStartupOrderTests(GraphicsDeviceFixture fixture) => _fixture = fixture;

    // Initializing on top of Gum another fixture still owns is unsupported (see ServiceShutdownTests).
    private static bool GumIsOwnedElsewhere => SystemManagers.Default is not null;

    private class RecordingScreen : Screen
    {
        public int FirstRandom;
        public bool WasInjectedInputOnly;

        public override void CustomInitialize()
        {
            FirstRandom = Engine.Random.Next();
            WasInjectedInputOnly = Engine.Input.IsInjectedInputOnly;
        }
    }

    [Fact]
    public void EnableAutomationMode_AfterInitialize_FirstScreenSeesSeededRandomAndInjectedInput()
    {
        var game = _fixture.Game;
        if (game is null || GumIsOwnedElsewhere)
            return;

        int seed = 1234;
        int expected = new GameRandom(seed).Next();
        var engine = new FlatRedBallService();
        try
        {
            engine.Initialize(game);
            engine.StartAutomationMode(seed, input: new StringReader(string.Empty));
            engine.Start<RecordingScreen>();

            var screen = (RecordingScreen)engine.CurrentScreen;
            screen.FirstRandom.ShouldBe(expected);
            screen.WasInjectedInputOnly.ShouldBeTrue();
        }
        finally
        {
            engine.Shutdown();
        }
    }

    [Fact]
    public void EnableAutomationMode_BeforeInitializeOfScreen_FirstScreenSeesSeededRandomAndInjectedInput()
    {
        var game = _fixture.Game;
        if (game is null || GumIsOwnedElsewhere)
            return;

        int seed = 1234;
        int expected = new GameRandom(seed).Next();
        var engine = new FlatRedBallService();
        try
        {
            engine.StartAutomationMode(seed, input: new StringReader(string.Empty));
            engine.Initialize<RecordingScreen>(game);

            var screen = (RecordingScreen)engine.CurrentScreen;
            screen.FirstRandom.ShouldBe(expected);
            screen.WasInjectedInputOnly.ShouldBeTrue();
        }
        finally
        {
            engine.Shutdown();
        }
    }

    [Fact]
    public void EnableAutomationMode_WithoutAutoFlag_IsNoOp()
    {
        var engine = new FlatRedBallService();
        var originalRandom = engine.Random;

        engine.EnableAutomationMode(seed: 1234, args: new[] { "Game.exe", "--frb-auto-hide" });

        engine.Random.ShouldBeSameAs(originalRandom);
        engine.Input.IsInjectedInputOnly.ShouldBeFalse();
    }
}
