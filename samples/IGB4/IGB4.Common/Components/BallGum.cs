using Gum.Converters;
using Gum.DataTypes;
using Gum.Managers;
using Gum.Wireframe;

using RenderingLibrary.Graphics;

using System.Linq;

namespace IGB4.Components
{
    partial class BallGum
    {
        partial void CustomInitialize()
        {

        }

        private (byte Fill, byte Stroke)[]? _baseAlphas;

        /// <summary>
        /// Fades every shape in the ball relative to its authored alpha. Gum containers have no
        /// alpha of their own, so each shape is faded directly.
        /// </summary>
        public void SetOpacity(float opacity)
        {
            opacity = System.Math.Clamp(opacity, 0f, 1f);
            var circles = new[] { Circle, Outline, Sparkle };
            _baseAlphas ??= circles.Select(c => (c.FillColor.A, c.StrokeColor.A))
                .Append((Highlight.FillColor.A, Highlight.StrokeColor.A)).ToArray();
            for (int i = 0; i < circles.Length; i++)
            {
                circles[i].FillColor = circles[i].FillColor with { A = (byte)(_baseAlphas[i].Fill * opacity) };
                circles[i].StrokeColor = circles[i].StrokeColor with { A = (byte)(_baseAlphas[i].Stroke * opacity) };
            }
            Highlight.FillColor = Highlight.FillColor with { A = (byte)(_baseAlphas[3].Fill * opacity) };
        }
    }
}
