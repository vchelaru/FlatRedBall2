using System;
using System.IO;
using System.Runtime.CompilerServices;
using Apos.Shapes;
using Gum;
using Gum.Forms;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using KernSmith;
using KernSmith.Gum;
using KernSmith.Rasterizers.StbTrueType;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace MonoGameWebGumApos;

/// <summary>
/// Draws Apos.Shapes shapes directly, then a code-only Gum UI (Label, Button, Gum shapes, KernSmith .ttf
/// text) on top. Logs "[spike] ..." lines so a headless driver can find the button and confirm clicks.
/// Z switches to the oversampling view (Gum camera zoom 3, only one 16px text shown); O toggles
/// TextRuntime.UseFontOversampling.
/// </summary>
public class SpikeGame : Game
{
    private const string FontPath = "Fonts/LiberationSans-Regular.ttf";

    private readonly GraphicsDeviceManager _graphics;
    private ShapeBatch _shapes;
    private Label _clickLabel;
    private Button _button;
    private ContainerRuntime _mainView;
    private TextRuntime _zoomText;
    private bool _zoomView;
    private KeyboardState _lastKeys;
    private int _clicks;
    private int _frame;

    private static GumService GumUI => GumService.Default;

    public SpikeGame()
    {
        _graphics = new GraphicsDeviceManager(this);
        // Apos.Shapes' getting-started asks for HiDef on MonoGame.
        _graphics.GraphicsProfile = GraphicsProfile.HiDef;
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
    }

    protected override void LoadContent()
    {
        Log("LoadContent start");
        Log($"cwd={Directory.GetCurrentDirectory()} ttf exists={File.Exists(Path.Combine("Content", FontPath))}");
        _shapes = Try("Apos ShapeBatch ctor", () => new ShapeBatch(GraphicsDevice));

        // Same wiring as FlatRedBallService.Initialize on browser hosts, before Gum creates any text.
        Try("KernSmith setup", () =>
        {
            // StbTrueType's backend auto-discovery is reflection-based and trimmed away on wasm.
            RuntimeHelpers.RunClassConstructor(typeof(StbTrueTypeRasterizer).TypeHandle);
            CustomSetPropertyOnRenderable.InMemoryFontCreator =
                new KernSmithFontCreator(GraphicsDevice, RasterizerBackend.StbTrueType);
            TextRuntime.UseFontOversampling = true;
            return 0;
        });

        Try("Gum Initialize", () => { GumUI.Initialize(this, DefaultVisualsVersion.V3); return 0; });
        Try("Gum UseShapes", () => { GumUI.UseShapes(); return 0; });

        Try("Gum UI build", () => { BuildUi(); return 0; });
        Log("LoadContent done");
    }

    private void BuildUi()
    {
        _mainView = new ContainerRuntime { Width = 0, Height = 0 };
        _mainView.WidthUnits = Gum.DataTypes.DimensionUnitType.RelativeToParent;
        _mainView.HeightUnits = Gum.DataTypes.DimensionUnitType.RelativeToParent;
        _mainView.AddToRoot();

        var title = new Label { Text = "MonoGame web: Apos.Shapes + Gum + KernSmith fonts" };
        title.X = 20;
        title.Y = 10;
        _mainView.AddChild(title);

        _clickLabel = new Label { Text = "Clicks: 0" };
        _clickLabel.X = 20;
        _clickLabel.Y = 300;
        _mainView.AddChild(_clickLabel);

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
        _mainView.AddChild(_button);

        // Gum's own Apos-backed shapes (Gum.Shapes.MonoGame), drawn through Gum's ShapeRenderer.
        _mainView.AddChild(new CircleRuntime
        {
            X = 500, Y = 300, Width = 90, Height = 90,
            IsFilled = true, FillColor = Color.Orange,
        });
        _mainView.AddChild(new RectangleRuntime
        {
            X = 620, Y = 300, Width = 180, Height = 80,
            CornerRadius = 20, StrokeColor = Color.LightGreen, StrokeWidth = 4,
        });

        var gumLabel = new Label { Text = "Gum shapes (ShapeRenderer)" };
        gumLabel.X = 500;
        gumLabel.Y = 400;
        _mainView.AddChild(gumLabel);

        var aposLabel = new Label { Text = "Apos.Shapes ShapeBatch" };
        aposLabel.X = 300;
        aposLabel.Y = 230;
        _mainView.AddChild(aposLabel);

        // KernSmith: Liberation Sans .ttf rasterized at runtime at three sizes.
        _mainView.AddChild(new TextRuntime { X = 850, Y = 60, Font = FontPath, FontSize = 14, Text = "14px Liberation Sans" });
        _mainView.AddChild(new TextRuntime { X = 850, Y = 90, Font = FontPath, FontSize = 28, Text = "28px Liberation Sans" });
        _mainView.AddChild(new TextRuntime { X = 850, Y = 140, Font = FontPath, FontSize = 28, Text = "AVAWAY fi ff 0123 éñü" });
        _mainView.AddChild(new TextRuntime { X = 20, Y = 460, Font = FontPath, FontSize = 96, Text = "96px Liberation Sans" });

        // Shown only in the zoom view: a 16px text under camera zoom 3 (rebuilt at 48px when oversampling).
        _zoomText = new TextRuntime
        {
            X = 8, Y = 40, Font = FontPath, FontSize = 16,
            Visible = false,
        };
        UpdateZoomText();
        _zoomText.AddToRoot();
    }

    protected override void Update(GameTime gameTime)
    {
        var keys = Keyboard.GetState();
        if (keys.IsKeyDown(Keys.Z) && !_lastKeys.IsKeyDown(Keys.Z)) SetZoomView(!_zoomView);
        if (keys.IsKeyDown(Keys.O) && !_lastKeys.IsKeyDown(Keys.O))
        {
            TextRuntime.UseFontOversampling = !TextRuntime.UseFontOversampling;
            Log($"oversampling={TextRuntime.UseFontOversampling}");
            UpdateZoomText();
        }
        _lastKeys = keys;

        GumUI.Update(gameTime);
        base.Update(gameTime);
    }

    private void UpdateZoomText() =>
        _zoomText.Text = "MonoGame web: KernSmith, 16px text at camera zoom 3\n" +
            $"oversampling {(TextRuntime.UseFontOversampling ? "ON" : "OFF")}";

    private void SetZoomView(bool on)
    {
        _zoomView = on;
        _mainView.Visible = !on;
        _zoomText.Visible = on;
        GumUI.SystemManagers.Renderer.Camera.Zoom = on ? 3 : 1;
        Log($"zoom view={on}");
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(17, 24, 39));

        if (_shapes != null && !_zoomView)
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
            // Tells the driver where to click, in back-buffer pixels.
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
