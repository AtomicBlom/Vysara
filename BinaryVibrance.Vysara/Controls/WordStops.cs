using System.Buffers;
using System.Globalization;
using System.Text;

namespace BinaryVibrance.Vysara.Controls;

/// <summary>
/// Where the caret of a text field stops as it goes a word at a time: the beginning of each run of letters and digits, and of
/// each run of punctuation. The blanks after a run belong to it, so the caret goes past them. For what people type, these are
/// the stops of the edit control under WinUI's TextBox.
/// </summary>
internal static class WordStops
{
	private enum Kind
	{
		Blank,
		Tab,
		Word,
		Katakana,
		Ideograph,
		Emoji,
		Punctuation,
	}

	/// <summary>The beginning of the word after the one at <paramref name="index"/>, or the end of the text.</summary>
	public static int After(ReadOnlySpan<char> text, int index)
	{
		if (index < text.Length && KindAt(text, index) is var kind && kind != Kind.Blank)
		{
			do
				index = EndOfCharacter(text, index);
			while (index < text.Length && IsRun(kind) && KindAt(text, index) == kind);
		}
		while (index < text.Length && KindAt(text, index) == Kind.Blank)
			index++;
		return index;
	}

	/// <summary>The beginning of the word at <paramref name="index"/>, or of the one before where that is already its beginning.</summary>
	public static int Before(ReadOnlySpan<char> text, int index)
	{
		while (index > 0 && KindAt(text, index - 1) == Kind.Blank)
			index--;
		if (index == 0)
			return 0;
		var start = StartOfCharacter(text, index - 1);
		var kind = KindAt(text, start);
		while (start > 0 && IsRun(kind))
		{
			var previous = StartOfCharacter(text, start - 1);
			if (KindAt(text, previous) != kind)
				break;
			start = previous;
		}
		return start;
	}

	/// <summary>Whether a word begins at <paramref name="index"/>, or the text ends there.</summary>
	public static bool IsAt(ReadOnlySpan<char> text, int index) => index == 0 || index >= text.Length || After(text, Before(text, index)) == index;

	/// <summary>Whether <paramref name="index"/> is between the two halves of a surrogate pair.</summary>
	public static bool IsInPair(ReadOnlySpan<char> text, int index) =>
		index > 0 && index < text.Length && char.IsSurrogatePair(text[index - 1], text[index]);

	// Each tab is a stop, and so is each ideograph, as nothing in the text says where a word of those ends
	private static bool IsRun(Kind kind) => kind is not (Kind.Tab or Kind.Ideograph);

	private static int StartOfCharacter(ReadOnlySpan<char> text, int index)
	{
		while (index > 0 && IsPartOfLast(text, index))
			index--;
		return index;
	}

	private static int EndOfCharacter(ReadOnlySpan<char> text, int index)
	{
		index++;
		while (index < text.Length && IsPartOfLast(text, index))
			index++;
		return index;
	}

	// The second half of a surrogate pair, an accent, or what joins or hyphenates without being seen
	private static bool IsPartOfLast(ReadOnlySpan<char> text, int index) =>
		IsInPair(text, index)
			|| char.GetUnicodeCategory(text[index]) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format;

	private static Kind KindAt(ReadOnlySpan<char> text, int index) => text[index] switch
	{
		'\t' => Kind.Tab,
		'\'' or '\u2019' when IsInAWord(text, index) => Kind.Word,
		>= '\u3040' and <= '\u309F' or >= '\u3400' and <= '\u4DBF' or >= '\u4E00' and <= '\u9FFF' or >= '\uF900' and <= '\uFAFF' => Kind.Ideograph,
		>= '\u30A0' and <= '\u30FF' or >= '\uFF66' and <= '\uFF9F' => Kind.Katakana,
		_ when IsEmoji(text[index..]) => Kind.Emoji,
		var character => char.IsWhiteSpace(character) ? Kind.Blank : IsPunctuation(character) ? Kind.Punctuation : Kind.Word,
	};

	// There are letters beyond the first 65,536 characters too
	private static bool IsEmoji(ReadOnlySpan<char> text) => char.IsHighSurrogate(text[0]) && Rune.DecodeFromUtf16(text, out var rune, out _) == OperationStatus.Done && Rune.IsSymbol(rune);

	// Arrows, and whatever else isn't on most keyboards, go with the letters
	private static bool IsPunctuation(char character) => char.IsPunctuation(character) || char.IsSymbol(character) && character < '\u0100';

	private static bool IsInAWord(ReadOnlySpan<char> text, int index) =>
		index > 0 && index < text.Length - 1 && char.IsLetterOrDigit(text[StartOfCharacter(text, index - 1)]) && char.IsLetterOrDigit(text[index + 1]);
}
