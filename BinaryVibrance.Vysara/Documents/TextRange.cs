namespace BinaryVibrance.Vysara.Documents;

/// <summary>
/// Part of a text, as WinUI's <c>TextRange</c>: <paramref name="Length"/> characters (UTF-16 units, as a string counts
/// them) from <paramref name="StartIndex"/>. What reaches past the text is ignored, so a range may be given before the
/// text it is for is all there.
/// </summary>
public record struct TextRange(int StartIndex, int Length);
