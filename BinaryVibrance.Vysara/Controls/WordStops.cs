using System.Globalization;

namespace BinaryVibrance.Vysara.Controls;

/// <summary>
/// Where the caret of a text field stops as it goes a word at a time: the beginning of each run of letters and digits, and of
/// each run of punctuation. The blanks after a run belong to it, so the caret goes past them. These are the stops of the
/// edit control under WinUI's TextBox.
/// </summary>
internal static class WordStops
{
	private enum Kind
	{
		Blank,
		Tab,
		Letter,
		Ideograph,
		Punctuation,
	}

	/// <summary>The beginning of the word after the one at <paramref name="index"/>, or the end of the text.</summary>
	public static int After(ReadOnlySpan<char> text, int index)
	{
		if (index < text.Length && KindAt(text, index) != Kind.Blank)
			index = EndOfRun(text, index);
		while (index < text.Length && KindAt(text, index) == Kind.Blank)
			index++;
		return index;
	}

	/// <summary>The beginning of the word at <paramref name="index"/>, or of the one before where that is already its beginning.</summary>
	public static int Before(ReadOnlySpan<char> text, int index)
	{
		while (index > 0 && KindAt(text, index - 1) == Kind.Blank)
			index--;
		return index == 0 ? 0 : StartOfRun(text, index - 1);
	}

	/// <summary>Whether a word begins at <paramref name="index"/>, or the text ends there.</summary>
	public static bool IsAt(ReadOnlySpan<char> text, int index) => index == 0 || index >= text.Length || After(text, Before(text, index)) == index;

	private static int EndOfRun(ReadOnlySpan<char> text, int index)
	{
		var kind = KindAt(text, index);
		index++;
		while (index < text.Length && (GoesOn(kind) && KindAt(text, index) == kind || IsPartOfLast(text, index)))
			index++;
		return index;
	}

	private static int StartOfRun(ReadOnlySpan<char> text, int index)
	{
		while (index > 0 && IsPartOfLast(text, index))
			index--;
		var kind = KindAt(text, index);
		while (index > 0 && GoesOn(kind) && KindAt(text, index - 1) == kind)
			index--;
		return index;
	}

	// Each tab is a stop, and so is each ideograph, as nothing in the text says where a word of those ends
	private static bool GoesOn(Kind kind) => kind is Kind.Letter or Kind.Punctuation;

	// The second half of a surrogate pair, or an accent
	private static bool IsPartOfLast(ReadOnlySpan<char> text, int index) =>
		index > 0 && (char.IsLowSurrogate(text[index]) && char.IsHighSurrogate(text[index - 1])
			|| char.GetUnicodeCategory(text[index]) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark);

	private static Kind KindAt(ReadOnlySpan<char> text, int index)
	{
		var character = text[index];
		if (character == '\t')
			return Kind.Tab;
		if (char.IsWhiteSpace(character))
			return Kind.Blank;
		if (IsPartOfLast(text, index))
			return KindAt(text, index - 1);
		if (character is >= '\u3040' and <= '\u309F' or >= '\u3400' and <= '\u4DBF' or >= '\u4E00' and <= '\u9FFF' or >= '\uF900' and <= '\uFAFF')
			return Kind.Ideograph;
		return char.IsLetterOrDigit(character) || IsApostropheInAWord(text, index) ? Kind.Letter : Kind.Punctuation;
	}

	private static bool IsApostropheInAWord(ReadOnlySpan<char> text, int index) =>
		text[index] is '\'' or '\u2019' && index > 0 && index < text.Length - 1 && char.IsLetterOrDigit(text[index - 1]) && char.IsLetterOrDigit(text[index + 1]);
}
