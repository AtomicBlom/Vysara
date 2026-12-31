using System.Numerics;

namespace BinaryVibrance.Vysara.Composition;

/// <summary>
/// One drawing of a glyph, as an <see cref="IGlyphTransformer"/> asks for it: a new one draws the glyph as it was laid
/// out. It is scaled and then turned about <see cref="GlyphPlacement.Origin"/>, and then moved. A
/// <see langword="default"/> one has no size and no opacity, and draws nothing.
/// </summary>
public record struct GlyphAppearance
{
	public GlyphAppearance()
	{
	}

	/// <summary>How far it is moved, in EM, y down, as <see cref="GlyphRunContent.ShadowOffset"/> is a shadow's, so it is the same at
	/// any size of text. A distance in the run's own units, such as one from <see cref="GlyphPlacement.Origin"/>, is divided by
	/// <see cref="GlyphPlacement.FontSize"/>.</summary>
	public Vector2 Offset { get; set; }

	/// <summary>
	/// How many times its size it is, across and down, its outline with it. Its edge stays one surface pixel wide at
	/// any uniform scale, and its shadow lies as far from it as ever.
	/// </summary>
	public Vector2 Scale { get; set; } = Vector2.One;

	/// <summary>How far it is turned, in degrees, clockwise.</summary>
	public float Rotation { get; set; }

	/// <summary>How much of it there is, from 0 to 1, its shadow and its outline included. Each is faded by itself, so
	/// where the glyph is faded its outline shows through it.</summary>
	public float Opacity { get; set; } = 1f;

	/// <summary>The width of its edge, in EM, as <see cref="GlyphRunContent.ShadowSoftness"/> is a shadow's: it fades from
	/// full to none across a band this wide, centred on its outline. 0 is a sharp edge. It adds to a shadow's own, and is
	/// drawn clamped to what the font's field holds (<see cref="FontAtlas.DistanceRangeEm"/>).</summary>
	public float Softness { get; set; }

	/// <summary>
	/// What the glyph is painted in, or null for what the run paints it with, whose gradient goes with the glyph. Its
	/// shadow and its outline keep their own paint.
	/// </summary>
	public HdrColor? Color { get; set; }

	/// <summary>
	/// Where it puts what is laid out at <paramref name="fontSize"/>, scaled and turned about
	/// <paramref name="pivot"/>.
	/// </summary>
	internal readonly Matrix3x2 ToMatrix(Vector2 pivot, float fontSize)
	{
		var moved = Matrix3x2.CreateTranslation(Offset * fontSize);
		if (Rotation == 0f && Scale == Vector2.One)
			return moved;
		return Matrix3x2.CreateScale(Scale, pivot) * Matrix3x2.CreateRotation(Rotation * (MathF.PI / 180f), pivot) * moved;
	}
}
