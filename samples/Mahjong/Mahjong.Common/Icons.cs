using Gum.Wireframe;
using static Mahjong.ShapeArt;
using Color = Microsoft.Xna.Framework.Color;

namespace Mahjong;

public enum HudIcon { Back, Settings, Hint, Undo, Shuffle }

/// <summary>Simple shape icons for the ivory HUD buttons, drawn into a button's <c>IconArt</c> container.</summary>
internal static class Icons
{
    public static void Draw(GraphicalUiElement art, HudIcon icon, Color color)
    {
        Clear(art);
        float s = art.Width;
        float t = s * 0.09f;
        float P(float f) => f * s;
        switch (icon)
        {
            case HudIcon.Back:
                Bar(art, P(0.58f), P(0.3f), P(0.38f), P(0.5f), t, color);
                Bar(art, P(0.38f), P(0.5f), P(0.58f), P(0.7f), t, color);
                break;
            case HudIcon.Settings:
                for (int i = 0; i < 8; i++)
                {
                    float a = i * MathF.PI / 4;
                    Bar(art, P(0.5f) + MathF.Cos(a) * P(0.2f), P(0.5f) + MathF.Sin(a) * P(0.2f),
                        P(0.5f) + MathF.Cos(a) * P(0.29f), P(0.5f) + MathF.Sin(a) * P(0.29f), t * 1.1f, color);
                }
                Ring(art, P(0.5f), P(0.5f), P(0.19f), t * 1.1f, color);
                break;
            case HudIcon.Hint:
                Disc(art, P(0.5f), P(0.4f), P(0.19f), color);
                Box(art, P(0.5f), P(0.62f), P(0.18f), P(0.08f), color, P(0.02f));
                Box(art, P(0.5f), P(0.71f), P(0.13f), P(0.06f), color, P(0.03f));
                break;
            case HudIcon.Undo:
                Bar(art, P(0.3f), P(0.42f), P(0.6f), P(0.42f), t, color);
                Bar(art, P(0.6f), P(0.42f), P(0.7f), P(0.52f), t, color);
                Bar(art, P(0.7f), P(0.52f), P(0.6f), P(0.66f), t, color);
                Bar(art, P(0.6f), P(0.66f), P(0.44f), P(0.66f), t, color);
                Bar(art, P(0.3f), P(0.42f), P(0.42f), P(0.3f), t, color);
                Bar(art, P(0.3f), P(0.42f), P(0.42f), P(0.54f), t, color);
                break;
            case HudIcon.Shuffle:
                Bar(art, P(0.26f), P(0.34f), P(0.72f), P(0.66f), t, color);
                Bar(art, P(0.26f), P(0.66f), P(0.72f), P(0.34f), t, color);
                Bar(art, P(0.74f), P(0.66f), P(0.6f), P(0.66f), t, color);
                Bar(art, P(0.74f), P(0.66f), P(0.74f), P(0.52f), t, color);
                Bar(art, P(0.74f), P(0.34f), P(0.6f), P(0.34f), t, color);
                Bar(art, P(0.74f), P(0.34f), P(0.74f), P(0.48f), t, color);
                break;
        }
    }
}
