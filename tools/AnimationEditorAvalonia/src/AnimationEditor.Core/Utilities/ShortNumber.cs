using System;
using System.Globalization;

namespace AnimationEditor.Core.Utilities;

/// <summary>
/// Drops the noise a stored float adds to a calculation, so 0.1 divided by 1.2 and multiplied by 1.2 is 0.1 again,
/// not 0.099999994.
/// </summary>
public static class ShortNumber
{
    // One step between neighboring floats, relative to the value: what a float input can be off by.
    private const double FloatStep = 1.2e-7;

    /// <summary>
    /// The number of at most six significant digits that <paramref name="value"/> equals within a float's precision, or
    /// <paramref name="value"/> itself when there is none.
    /// </summary>
    public static double WithoutFloatNoise(double value)
    {
        if (value == 0 || !double.IsFinite(value)) return value;
        double rounded = double.Parse(value.ToString("G6", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        return Math.Abs(rounded - value) <= Math.Abs(value) * FloatStep ? rounded : value;
    }

    /// <inheritdoc cref="WithoutFloatNoise(double)"/>
    public static decimal WithoutFloatNoise(decimal value)
    {
        double exact = (double)value, rounded = WithoutFloatNoise(exact);
        return rounded == exact ? value : (decimal)rounded;
    }
}
