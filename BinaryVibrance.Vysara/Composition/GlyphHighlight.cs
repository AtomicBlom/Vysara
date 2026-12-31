namespace BinaryVibrance.Vysara.Composition;

/// <summary>
/// Part of a <see cref="GlyphRunContent"/>'s text painted by a brush of its own: the characters from
/// <paramref name="Start"/> up to but not including <paramref name="End"/>. A glyph is painted as the character it comes
/// from is, and one that stands for several, a ligature, as the first of them.
/// </summary>
/// <param name="Start">The index of its first character in the run's text.</param>
/// <param name="End">The index after its last.</param>
/// <param name="Brush">What paints its glyphs, a gradient measured over the run's box, or null to draw none of them. Changes
/// inside the brush are versioned by the brush, not by the run.</param>
public readonly record struct GlyphHighlight(int Start, int End, CompositionBrush? Brush);
