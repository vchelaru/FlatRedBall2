using System;
using Gum.DataTypes;
using Gum.Converters;
using RenderingLibrary.Graphics;

namespace Solitaire.Components
{
    partial class FoundationSlot
    {
        private float _iconWidth;
        private float _iconHeight;
        private DimensionUnitType _iconWidthUnits;
        private DimensionUnitType _iconHeightUnits;

        partial void CustomInitialize()
        {
            _iconWidth = SpriteInstance.Width;
            _iconHeight = SpriteInstance.Height;
            _iconWidthUnits = SpriteInstance.WidthUnits;
            _iconHeightUnits = SpriteInstance.HeightUnits;
        }

        /// <summary>
        /// Fits the suit icon in the top <paramref name="visibleHeight"/> of the slot: the part the
        /// next foundation leaves uncovered when the foundations overlap down a column.
        /// </summary>
        public void SetVisibleHeight(float visibleHeight)
        {
            bool isCovered = visibleHeight < Visual.Height;
            if (isCovered)
            {
                SpriteInstance.WidthUnits = SpriteInstance.HeightUnits = DimensionUnitType.Absolute;
                SpriteInstance.Width = SpriteInstance.Height = visibleHeight * 0.7f;
            }
            else
            {
                SpriteInstance.WidthUnits = _iconWidthUnits;
                SpriteInstance.HeightUnits = _iconHeightUnits;
                SpriteInstance.Width = _iconWidth;
                SpriteInstance.Height = _iconHeight;
            }
            SpriteInstance.YUnits = GeneralUnitType.PixelsFromSmall;
            SpriteInstance.YOrigin = VerticalAlignment.Center;
            SpriteInstance.Y = MathF.Min(visibleHeight, Visual.Height) / 2f;
        }
    }
}
