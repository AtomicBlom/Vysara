namespace BinaryVibrance.Vysara.Composition;

/// <summary>
/// Says how each glyph of a <see cref="GlyphRunContent"/> is drawn, once the run has been laid out: moved, scaled, turned,
/// faded, softened or in another colour, and any number of times, none included. It changes nothing of the layout.
/// <para>
/// A compositor asks it about each glyph as it draws the run, once for each layer the run has (its shadow, its outline and
/// the glyphs), and again whenever the surface is drawn anew. So what it says must come only from what it is given and
/// what it holds, and whoever changes what it holds calls <see cref="GlyphRunContent.InvalidateTransformer"/>.
/// </para>
/// <para>
/// It is asked in the middle of drawing the run, so it must not change the run, nor the text block that the run is of. If it
/// throws, the surface keeps the last frame it drew, the exception leaves the host's render, and it is asked again on the
/// next frame.
/// </para>
/// </summary>
public interface IGlyphTransformer
{
	/// <summary>Add a <see cref="GlyphAppearance"/> to <paramref name="appearances"/>, which is empty, for each time that
	/// <paramref name="glyph"/> is to be drawn, a later one over an earlier.</summary>
	void Transform(in GlyphPlacement glyph, List<GlyphAppearance> appearances);
}
