using System;
using Apos.Shapes;
using Gum.Forms;
using Gum.Forms.Controls;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Gum;
using Gum.GueDeriving;

namespace MonoGameWebGumApos;

/// <summary>
/// Draws Apos.Shapes shapes directly, then a code-only Gum UI (Label, Button, Gum shapes) on top.
/// Logs "[spike] ..." lines to the console so a headless driver can find the button and confirm clicks.
/// </summary>
public class SpikeGame : Game
{
    private readonly GraphicsDeviceManager _graphics;
    private ShapeBatch _shapes;
    private Label _clickLabel;
    private Button _button;
    private int _clicks;
    private int _frame;

    private static GumService GumUI => GumService.Default;

    public SpikeGame()
    {
        _graphics = new GraphicsDeviceManager(this);
        // Apos.Shapes' getting-started asks for HiDef on MonoGame.
        _graphics.GraphicsProfile = GraphicsProfile.HiDef;
        IsMouseVisible = true;
    }

    protected override void LoadContent()
    {
        Log("LoadContent start");
        _shapes = Try("Apos ShapeBatch ctor", () => new ShapeBatch(GraphicsDevice));

        Try("Gum Initialize", () => { GumUI.Initialize(this, DefaultVisualsVersion.V3); return 0; });
        Try("Gum UseShapes", () => { GumUI.UseShapes(); return 0; });

        Try("Gum UI build", () => { BuildUi(); return 0; });
        Log("LoadContent done");
    }

    private void BuildUi()
    {
        var title = new Label { Text = "MonoGame web: Apos.Shapes + Gum" };
        title.X = 20;
        title.Y = 10;
        title.AddToRoot();

        _clickLabel = new Label { Text = "Clicks: 0" };
        _clickLabel.X = 20;
        _clickLabel.Y = 300;
        _clickLabel.AddToRoot();

        _button = new Button { Text = "Click me" };
        _button.X = 20;
        _button.Y = 340;
        _button.Width = 200;
        _button.Height = 50;
        _button.Click += (_, _) =>
        {
            _clicks++;
            _clickLabel.Text = $"Clicks: {_clicks}";
            Log($"button clicked {_clicks}");
        };
        _button.AddToRoot();

        // Gum's own Apos-backed shapes (Gum.Shapes.MonoGame), drawn through Gum's ShapeRenderer.
        var gumCircle = new CircleRuntime
        {
            X = 500, Y = 300, Width = 90, Height = 90,
            IsFilled = true, FillColor = Color.Orange,
        };
        gumCircle.AddToRoot();

        var gumRect = new RectangleRuntime
        {
            X = 620, Y = 300, Width = 180, Height = 80,
            CornerRadius = 20, StrokeColor = Color.LightGreen, StrokeWidth = 4,
        };
        gumRect.AddToRoot();

        var gumLabel = new Label { Text = "Gum shapes (ShapeRenderer)" };
        gumLabel.X = 500;
        gumLabel.Y = 400;
        gumLabel.AddToRoot();

        var aposLabel = new Label { Text = "Apos.Shapes ShapeBatch" };
        aposLabel.X = 300;
        aposLabel.Y = 230;
        aposLabel.AddToRoot();
    }

    protected override void Update(GameTime gameTime)
    {
        GumUI.Update(gameTime);
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(17, 24, 39));

        if (_shapes != null)
        {
            Try("Apos draw", () =>
            {
                _shapes.Begin();
                _shapes.FillCircle(new Vector2(100, 150), 50, new Color(96, 165, 250));
                // DrawRectangle(xy, size, fill, border, thickness, rounded)
                _shapes.DrawRectangle(new Vector2(200, 100), new Vector2(160, 100), new Color(220, 38, 38), Color.White, 4f, 20f);
                _shapes.DrawLine(new Vector2(400, 100), new Vector2(700, 200), 6f, Color.Yellow, Color.Black, 1f);
                _shapes.End();
                return 0;
            }, once: true);
        }

        Try("Gum draw", () => { GumUI.Draw(); return 0; }, once: true);

        _frame++;
        if (_frame == 30 && _button != null)
        {
            // Tells the driver where to click, in CSS pixels relative to the back buffer.
            var pp = GraphicsDevice.PresentationParameters;
            Log($"ready button={_button.Visual.AbsoluteLeft + _button.Width / 2},{_button.Visual.AbsoluteTop + _button.Height / 2} backbuffer={pp.BackBufferWidth}x{pp.BackBufferHeight}");
        }
        base.Draw(gameTime);
    }

    private readonly System.Collections.Generic.HashSet<string> _reported = new();

    private T Try<T>(string what, Func<T> action, bool once = false)
    {
        try
        {
            var result = action();
            if (!once || _reported.Add(what + ":ok")) Log($"{what}: ok");
            return result;
        }
        catch (Exception ex)
        {
            if (!once || _reported.Add(what + ":fail")) Log($"{what}: FAILED {ex}");
            return default;
        }
    }

    private static void Log(string message) => Console.WriteLine("[spike] " + message);
}
