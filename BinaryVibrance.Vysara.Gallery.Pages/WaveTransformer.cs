using System.Numerics;
using BinaryVibrance.Vysara.Composition;
using BinaryVibrance.Vysara.Extensions;

namespace BinaryVibrance.Vysara.Gallery;

/// <summary>Letters that ride a wave, each turned to lie along it, with a soft, faint copy of itself behind it.</summary>
public sealed class WaveTransformer : TextTransformer
{
	public static readonly DependencyProperty<WaveTransformer, float> HeightProperty =
		DependencyProperty.Register(nameof(Height), new PropertyMetadata<WaveTransformer, float> { DefaultValue = 0.25f, Invalidates = InvalidationFlags.Render });

	/// <summary>How far a letter goes from where it was laid out, in EM.</summary>
	public float Height { get => GetValue(HeightProperty); set => SetValue(HeightProperty, value); }

	public override void Transform(in GlyphPlacement glyph, List<GlyphAppearance> appearances)
	{
		var along = glyph.Origin.X / glyph.FontSize * 0.9f;
		var letter = new GlyphAppearance
		{
			Offset = new Vector2(0f, MathF.Sin(along) * Height * glyph.FontSize),
			Rotation = MathF.Atan(MathF.Cos(along) * Height * 0.9f) * (180f / MathF.PI),
		};
		appearances.Add(letter with { Offset = letter.Offset + new Vector2(-0.12f, 0.12f) * glyph.FontSize, Opacity = 0.2f, Softness = 0.25f });
		appearances.Add(letter);
	}
}
