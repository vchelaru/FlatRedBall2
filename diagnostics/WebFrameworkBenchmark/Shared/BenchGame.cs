using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace WebFrameworkBenchmark;

/// <summary>
/// Identical scenario code for both web heads. Picks a scenario from the page query
/// (?scenario=sameTexture&amp;count=10000), runs a warmup, then measures per-frame CPU time
/// (Update start to Draw end) and the frame interval (time between rAF-driven ticks), and prints
/// one "[bench] {json}" console line. No content pipeline: every texture and the font are built in code.
/// </summary>
[SupportedOSPlatform("browser")]
public class BenchGame : Game
{
#if MONOGAME
    const string Framework = "MonoGame";
#else
    const string Framework = "KNI";
#endif
    const int Width = 1280, Height = 720, SpriteSize = 32;

    readonly GraphicsDeviceManager _graphics;
    readonly string _scenario;
    readonly int _count, _warmupFrames, _measureFrames;
    readonly double _maxMeasureSeconds;

    SpriteBatch _batch;
    Texture2D _white;
    readonly Texture2D[] _textures = new Texture2D[16];
    Texture2D _atlas;
    readonly Rectangle[] _atlasCells = new Rectangle[16];
    SpriteFont _font;
    RenderTarget2D[] _targets;

    float[] _x, _y, _vx, _vy, _rot, _scale, _depth;
    Color[] _tint;
    static readonly string[] Strings = BuildStrings();

    readonly List<double> _cpuMs = new(), _intervalMs = new();
    long _frameStart, _lastTickStart;
    int _frame;
    double _measureStartMs = -1;
    bool _reported;

    public BenchGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = Width,
            PreferredBackBufferHeight = Height,
            SynchronizeWithVerticalRetrace = false,
        };
        IsFixedTimeStep = false;

        var q = ParseQuery(BrowserInterop.Query());
        _scenario = q.TryGetValue("scenario", out var s) ? s : "sameTexture";
        _count = Int(q, "count", 2000);
        _warmupFrames = Int(q, "warmup", 60);
        _measureFrames = Int(q, "frames", 300);
        _maxMeasureSeconds = Int(q, "maxSeconds", 10);
    }

    protected override void LoadContent()
    {
        _batch = new SpriteBatch(GraphicsDevice);
        _white = MakeTexture(SpriteSize, SpriteSize, (x, y) => Checker(x, y, Color.White, Color.LightGray));
        for (int i = 0; i < _textures.Length; i++)
        {
            var c = Hue(i / 16f);
            _textures[i] = MakeTexture(SpriteSize, SpriteSize, (x, y) => Checker(x, y, c, Color.Black));
        }
        _atlas = MakeTexture(128, 128, (x, y) => Checker(x, y, Hue(((y / 32) * 4 + x / 32) / 16f), Color.Black));
        for (int i = 0; i < 16; i++) _atlasCells[i] = new Rectangle((i % 4) * 32, (i / 4) * 32, 32, 32);
        _font = MakeFont();
        if (_scenario == "renderTarget")
        {
            _targets = new RenderTarget2D[4];
            for (int i = 0; i < 4; i++) _targets[i] = new RenderTarget2D(GraphicsDevice, Width / 2, Height / 2);
        }

        var rng = new Random(1234);
        int n = Math.Max(_count, 1);
        _x = new float[n]; _y = new float[n]; _vx = new float[n]; _vy = new float[n];
        _rot = new float[n]; _scale = new float[n]; _depth = new float[n]; _tint = new Color[n];
        for (int i = 0; i < n; i++)
        {
            _x[i] = (float)rng.NextDouble() * Width;
            _y[i] = (float)rng.NextDouble() * Height;
            _vx[i] = (float)(rng.NextDouble() * 200 - 100);
            _vy[i] = (float)(rng.NextDouble() * 200 - 100);
            _rot[i] = (float)(rng.NextDouble() * MathHelper.TwoPi);
            _scale[i] = 0.5f + (float)rng.NextDouble();
            _depth[i] = (float)rng.NextDouble();
            _tint[i] = Hue((float)rng.NextDouble());
        }
    }

    protected override void Update(GameTime gameTime)
    {
        long now = Stopwatch.GetTimestamp();
        if (_lastTickStart != 0 && _frame > _warmupFrames)
            _intervalMs.Add((now - _lastTickStart) * 1000.0 / Stopwatch.Frequency);
        _lastTickStart = now;
        _frameStart = now;

        // Fixed step so every framework moves the sprites identically regardless of frame rate.
        const float dt = 1f / 60f;
        bool rotate = _scenario == "atlasSorted";
        for (int i = 0; i < _count; i++)
        {
            float x = _x[i] + _vx[i] * dt, y = _y[i] + _vy[i] * dt;
            if (x < 0 || x > Width) { _vx[i] = -_vx[i]; x = Math.Clamp(x, 0, Width); }
            if (y < 0 || y > Height) { _vy[i] = -_vy[i]; y = Math.Clamp(y, 0, Height); }
            _x[i] = x; _y[i] = y;
            if (rotate) _rot[i] += 0.02f;
        }
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(Color.CornflowerBlue);
        switch (_scenario)
        {
            case "startup": break;
            case "sameTexture": DrawSameTexture(); break;
            case "manyTextures": DrawManyTextures(); break;
            case "atlasSorted": DrawAtlasSorted(); break;
            case "text": DrawText(); break;
            case "renderTarget": DrawRenderTargets(); break;
            default: throw new InvalidOperationException("Unknown scenario " + _scenario);
        }
        base.Draw(gameTime);

        double cpu = (Stopwatch.GetTimestamp() - _frameStart) * 1000.0 / Stopwatch.Frequency;
        _frame++;
        if (_frame == 1) ReportStartup();
        if (_frame > _warmupFrames && !_reported)
        {
            if (_measureStartMs < 0) _measureStartMs = BrowserInterop.Now();
            _cpuMs.Add(cpu);
            bool timeUp = BrowserInterop.Now() - _measureStartMs > _maxMeasureSeconds * 1000 && _cpuMs.Count >= 30;
            if (_cpuMs.Count >= _measureFrames || timeUp) Report();
        }
    }

    void DrawSameTexture()
    {
        _batch.Begin();
        for (int i = 0; i < _count; i++) _batch.Draw(_white, new Vector2(_x[i], _y[i]), Color.White);
        _batch.End();
    }

    void DrawManyTextures()
    {
        // Deferred + a texture change every sprite: one draw call per sprite.
        _batch.Begin();
        for (int i = 0; i < _count; i++) _batch.Draw(_textures[i & 15], new Vector2(_x[i], _y[i]), Color.White);
        _batch.End();
    }

    void DrawAtlasSorted()
    {
        var origin = new Vector2(16, 16);
        _batch.Begin(SpriteSortMode.BackToFront, BlendState.AlphaBlend);
        for (int i = 0; i < _count; i++)
            _batch.Draw(_atlas, new Vector2(_x[i], _y[i]), _atlasCells[i & 15], _tint[i], _rot[i], origin, _scale[i], SpriteEffects.None, _depth[i]);
        _batch.End();
    }

    void DrawText()
    {
        _batch.Begin();
        for (int i = 0; i < _count; i++) _batch.DrawString(_font, Strings[i & 15], new Vector2(_x[i], _y[i]), _tint[i]);
        _batch.End();
    }

    void DrawRenderTargets()
    {
        // Four quarter-size targets, each gets a quarter of the sprites, then composited 2x2: 5 target switches per frame.
        int per = _count / 4;
        for (int t = 0; t < 4; t++)
        {
            GraphicsDevice.SetRenderTarget(_targets[t]);
            GraphicsDevice.Clear(Hue(t / 4f) * 0.3f);
            _batch.Begin();
            for (int i = t * per; i < (t + 1) * per; i++) _batch.Draw(_white, new Vector2(_x[i] * 0.5f, _y[i] * 0.5f), Color.White);
            _batch.End();
        }
        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.CornflowerBlue);
        _batch.Begin();
        for (int t = 0; t < 4; t++) _batch.Draw(_targets[t], new Vector2((t % 2) * Width / 2, (t / 2) * Height / 2), Color.White);
        _batch.End();
    }

    void ReportStartup()
    {
        Console.WriteLine($"[bench-startup] {{\"framework\":\"{Framework}\",\"firstFrameMs\":{F(BrowserInterop.Now())}}}");
    }

    void Report()
    {
        _reported = true;
        int n = _cpuMs.Count, half = n / 2;
        var sorted = new List<double>(_cpuMs); sorted.Sort();
        var sortedInt = new List<double>(_intervalMs); sortedInt.Sort();
        double avgCpu = Avg(_cpuMs, 0, n), avgInt = Avg(_intervalMs, 0, _intervalMs.Count);
        var sb = new StringBuilder("[bench] {");
        sb.Append($"\"framework\":\"{Framework}\",\"scenario\":\"{_scenario}\",\"count\":{_count},\"frames\":{n},");
        sb.Append($"\"cpuAvgMs\":{F(avgCpu)},\"cpuP95Ms\":{F(sorted[(int)(n * 0.95)])},");
        sb.Append($"\"cpuFirstHalfMs\":{F(Avg(_cpuMs, 0, half))},\"cpuSecondHalfMs\":{F(Avg(_cpuMs, half, n))},");
        sb.Append($"\"intervalAvgMs\":{F(avgInt)},\"intervalP95Ms\":{F(sortedInt[(int)(sortedInt.Count * 0.95)])},\"fps\":{F(1000 / avgInt)},");
        sb.Append($"\"backBuffer\":\"{GraphicsDevice.PresentationParameters.BackBufferWidth}x{GraphicsDevice.PresentationParameters.BackBufferHeight}\",");
        sb.Append($"\"renderer\":\"{Esc(BrowserInterop.Renderer())}\",\"userAgent\":\"{Esc(BrowserInterop.UserAgent())}\"}}");
        Console.WriteLine(sb.ToString());
    }

    Texture2D MakeTexture(int w, int h, Func<int, int, Color> pixel)
    {
        var data = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) data[y * w + x] = pixel(x, y);
        var tex = new Texture2D(GraphicsDevice, w, h);
        tex.SetData(data);
        return tex;
    }

    // A blocky 8x12 bitmap font for chars 32..126; glyph shapes are hashed noise, which costs the
    // same to draw as real glyphs.
    SpriteFont MakeFont()
    {
        const int gw = 8, gh = 12, cols = 16, first = 32, last = 126;
        int rows = (last - first + cols) / cols;
        var tex = MakeTexture(cols * gw, rows * gh, (x, y) =>
        {
            int ch = (y / gh) * cols + x / gw;
            int lx = x % gw, ly = y % gh;
            bool on = ch != 0 && lx > 0 && lx < gw - 1 && ly > 1 && ly < gh - 1 && ((ch * 31 + lx * 7 + ly * 13) % 5) < 3;
            return on ? Color.White : Color.Transparent;
        });
        var bounds = new List<Rectangle>(); var crop = new List<Rectangle>(); var chars = new List<char>(); var kern = new List<Vector3>();
        for (int c = first; c <= last; c++)
        {
            int i = c - first;
            bounds.Add(new Rectangle((i % cols) * gw, (i / cols) * gh, gw, gh));
            crop.Add(new Rectangle(0, 0, gw, gh));
            chars.Add((char)c);
            kern.Add(new Vector3(0, gw, 1));
        }
        return new SpriteFont(tex, bounds, crop, chars, gh + 2, 0, kern, '?');
    }

    static string[] BuildStrings()
    {
        var s = new string[16];
        for (int i = 0; i < 16; i++) s[i] = $"Score {i * 7919:D7} Lv {i:D2}";
        return s;
    }

    static Color Checker(int x, int y, Color a, Color b) => ((x / 8 + y / 8) & 1) == 0 ? a : b;

    static Color Hue(float h)
    {
        float r = Math.Abs(h * 6 - 3) - 1, g = 2 - Math.Abs(h * 6 - 2), b = 2 - Math.Abs(h * 6 - 4);
        return new Color(Math.Clamp(r, 0, 1), Math.Clamp(g, 0, 1), Math.Clamp(b, 0, 1));
    }

    static double Avg(List<double> v, int from, int to)
    {
        if (to <= from) return 0;
        double sum = 0;
        for (int i = from; i < to; i++) sum += v[i];
        return sum / (to - from);
    }

    static Dictionary<string, string> ParseQuery(string search)
    {
        var d = new Dictionary<string, string>();
        foreach (var part in search.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            if (eq > 0) d[part[..eq]] = Uri.UnescapeDataString(part[(eq + 1)..]);
        }
        return d;
    }

    static int Int(Dictionary<string, string> q, string key, int fallback) =>
        q.TryGetValue(key, out var v) && int.TryParse(v, out var i) ? i : fallback;

    static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
