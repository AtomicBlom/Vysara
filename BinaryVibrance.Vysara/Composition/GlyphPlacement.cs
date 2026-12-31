using System.Numerics;

namespace BinaryVibrance.Vysara.Composition;

/// <summary>
/// Which glyph of a run an <see cref="IGlyphTransformer"/> is asked about, and where it lies as the run was laid out, in
/// the run's own units from its top left corner.
/// </summary>
/// <param name="Index">The index in the run's text of the character it comes from: the first of a ligature's, and the last
/// one kept for an ellipsis.</param>
/// <param name="Line">Which line it is on, counted from 0.</param>
/// <param name="Origin">The point of the baseline under the middle of the glyph: what it is scaled and turned about.</param>
/// <param name="FontSize">The run's font size, the EM.</param>
public readonly record struct GlyphPlacement(int Index, int Line, Vector2 Origin, float FontSize);
