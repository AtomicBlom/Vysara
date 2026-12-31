using System.Numerics;
using BinaryVibrance.Vysara.Composition;
using BinaryVibrance.Vysara.Extensions;

namespace BinaryVibrance.Vysara.Tests.Sample;

/// <summary>Letters that go up and down along a wave, which <see cref="Phase"/> moves along.</summary>
public sealed class WaveTransformer : TextTransformer
{
	public static readonly DependencyProperty<WaveTransformer, float> PhaseProperty =
		DependencyProperty.Register(nameof(Phase), new PropertyMetadata<WaveTransformer, float> { Invalidates = InvalidationFlags.Render });

	/// <summary>How far along the wave the first letter is, in radians.</summary>
	public float Phase { get => GetValue(PhaseProperty); set => SetValue(PhaseProperty, value); }

	public static readonly DependencyProperty<WaveTransformer, float> HeightProperty =
		DependencyProperty.Register(nameof(Height), new PropertyMetadata<WaveTransformer, float> { DefaultValue = 0.1f, Invalidates = InvalidationFlags.Render });

	/// <summary>How far a letter goes from where it was laid out, in EM.</summary>
	public float Height { get => GetValue(HeightProperty); set => SetValue(HeightProperty, value); }

	public override void Transform(in GlyphPlacement glyph, List<GlyphAppearance> appearances) =>
		appearances.Add(new GlyphAppearance { Offset = new Vector2(0f, MathF.Sin(Phase + glyph.Index) * Height * glyph.FontSize) });
}
