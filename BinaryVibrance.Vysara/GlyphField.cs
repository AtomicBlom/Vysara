using System.Numerics;
using BinaryVibrance.Vysara.Composition;

namespace BinaryVibrance.Vysara;

/// <summary>
/// How a glyph's quad reads its font's distance field: the edge moved out for an outline, and softened for a shadow or by a
/// transformer, both clamped to what the field holds at the size the glyph is drawn.
/// </summary>
internal readonly struct GlyphField
{
	/// <summary>The quad's <c>(screenPxRange, bias, softness, 0)</c>.</summary>
	public Vector4 Params { get; private init; }

	/// <summary>Whether there is anything to draw: not of an outline, of text so small that the field can't hold one past the
	/// edge's own ramp, nor of a glyph with no size.</summary>
	public bool Draws { get; private init; }

	/// <summary>Whether an outline is thinner than it was asked to be.</summary>
	public bool IsOutlineClamped { get; private init; }

	/// <param name="run">The run the glyph is in.</param>
	/// <param name="layer">What the quad draws.</param>
	/// <param name="stretch">How many surface pixels one of the run's units is, where it is the fewest.</param>
	/// <param name="softness">How much softer than the layer's own the edge is, in EM.</param>
	public static GlyphField Of(GlyphRunContent run, GlyphLayer layer, float stretch, float softness = 0f)
	{
		var font = run.Font;
		var screenPxRange = font.ScreenPxRange(run.FontSize * stretch);
		float bias = 0f, wanted = 0f;
		if (layer == GlyphLayer.Outline)
		{
			wanted = run.OutlineThickness / font.DistanceRangeEm;
			bias = MathF.Min(wanted, 0.5f - 0.5f / screenPxRange);
		}
		// The edge moved out leaves less of the field for it to fade across
		var soft = OrSharp(softness) + (layer == GlyphLayer.Shadow ? OrSharp(run.ShadowSoftness) : 0f);
		var ramp = MathF.Min(soft / font.DistanceRangeEm, 1f - 2f * MathF.Max(bias, 0f));
		return new GlyphField
		{
			Params = new Vector4(screenPxRange, bias, ramp, 0f),
			Draws = layer == GlyphLayer.Outline ? bias > 0f : screenPxRange > 0f,
			IsOutlineClamped = bias < wanted,
		};
	}

	// Less than none is none, and so is what isn't a number, which MathF.Max would let through to the shader.
	private static float OrSharp(float softness) => softness > 0f ? softness : 0f;
}
