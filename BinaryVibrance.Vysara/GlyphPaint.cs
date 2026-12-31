using System.Numerics;
using BinaryVibrance.Vysara.Composition;
using BinaryVibrance.Vysara.Drawing;

namespace BinaryVibrance.Vysara;

/// <summary>A brush made ready to paint the glyphs of one layer of a run: a colour, or a gradient over the run's box.</summary>
internal readonly struct GlyphPaint
{
	/// <summary>The colour, premultiplied, where there is no <see cref="Gradient"/>.</summary>
	public PremultipliedHdrColor Color { get; private init; }

	public CompositionGradientBrush? Gradient { get; private init; }

	/// <summary>Where <see cref="Gradient"/> lies.</summary>
	public GradientLine Line { get; private init; }

	/// <summary>What <see cref="Gradient"/>'s alpha is multiplied by.</summary>
	public float Opacity { get; private init; }

	/// <summary>Whether it paints at all. Glyphs are drawn from the font atlas, and a glyph prim samples one texture, so an
	/// image can't paint them: the text foregrounds refuse an image brush where it is set, and one put on the content
	/// directly draws nothing.</summary>
	public bool Draws { get; private init; }

	/// <summary>A colour of its own, faded by <paramref name="alpha"/>.</summary>
	public static GlyphPaint Of(HdrColor color, float alpha) => new() { Draws = true, Color = color.ToPremultiplied(alpha) };

	/// <summary>This paint with <paramref name="opacity"/> as much of it.</summary>
	public GlyphPaint Faded(float opacity)
	{
		if (opacity >= 1f)
			return this;
		var color = Color.ToVector4() * opacity;
		return this with { Color = PremultipliedHdrColor.FromPremultiplied(color.X, color.Y, color.Z, color.W), Opacity = Opacity * opacity };
	}

	/// <param name="brush">What to paint with, or null for nothing.</param>
	/// <param name="size">The run's box, which a gradient is measured over.</param>
	/// <param name="offset">How far the layer is moved, and a gradient with it.</param>
	/// <param name="alpha">The opacity above the brush's own.</param>
	public static GlyphPaint Of(CompositionBrush? brush, Vector2 size, Vector2 offset, float alpha) => brush switch
	{
		CompositionColorBrush color => new GlyphPaint { Draws = true, Color = color.Color.ToPremultiplied(alpha * color.Opacity) },
		CompositionLinearGradientBrush gradient => new GlyphPaint
		{
			Draws = true,
			Gradient = gradient,
			Line = GradientLine.For(gradient, size).Offset(offset),
			Opacity = alpha * gradient.Opacity,
		},
		_ => default,
	};
}
