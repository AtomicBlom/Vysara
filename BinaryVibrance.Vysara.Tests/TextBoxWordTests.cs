using System.Numerics;

using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Input;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// Going and deleting a word at a time in a <see cref="TextBox"/>. Every expected value here is what a real Windows edit control
/// (RICHEDIT50W of msftedit.dll, which WinUI's TextBox hands these keys to) did with the same text and the same keys.
/// </summary>
public sealed class TextBoxWordTests
{
	private static readonly Vector2 Surface = new(300f, 300f);

	[Test]
	[Arguments("hello big world", "6 10 15")]
	[Arguments("one,two, three", "3 4 7 9 14")]
	[Arguments("say (hello there) now", "4 5 11 16 18 21")]
	[Arguments("a  b   c", "3 7 8")]
	[Arguments("  leading", "2 9")]
	[Arguments("trailing  ", "10")]
	[Arguments("don't stop", "6 10")]
	[Arguments("it\u2019s rock\u2019n", "5 11")]
	[Arguments("'tis the dogs' tails", "1 5 9 13 15 20")]
	[Arguments("x''y", "1 3 4")]
	[Arguments("snake_case and-dash", "5 6 11 14 15 19")]
	[Arguments("x = y+1;", "2 4 5 6 7 8")]
	[Arguments("... wait", "4 8")]
	[Arguments("he said \"no\".", "3 8 9 11 13")]
	[Arguments("3.14 v1.2", "1 2 5 7 8 9")]
	[Arguments("foo()", "3 5")]
	[Arguments("a\t\tb \t c", "1 2 3 5 7 8")]
	[Arguments("a\u00A0b c", "2 4 5")]
	[Arguments("a\u2014b \u2026c", "1 2 4 5 6")]
	[Arguments("cafe\u0301 x", "6 7")]
	[Arguments("hi \U0001F600\U0001F600 yo", "3 8 10")]
	[Arguments("\u65E5\u672C\u8A9E \u30C6\u30B9\u30C8", "1 2 4 7")]
	[Arguments("\u3072\u3089\u304C\u306A\u30AB\u30BF\u6F22\u5B57abc", "1 2 3 4 6 7 8 11")]
	[Arguments("\uD55C\uAD6D\uC5B4 \uBB38\uC7A5", "4 6")]
	[Arguments("\u30AB\u30BFabc", "2 5")]
	[Arguments("wow!\U0001F600 x", "3 4 7 8")]
	[Arguments("a\U0001F600b.", "1 3 4 5")]
	[Arguments("\U0001F469\u200D\U0001F4BB x", "6 7")]
	[Arguments("a\U0001D400b c", "5 6")]
	[Arguments("!\u2764 \u2192", "1 3 4")]
	[Arguments("5\u20AC 20\u00B0C", "3 5 6 7")]
	[Arguments("cafe\u0301's e\u0301\u0301\u0301 f", "8 13 14")]
	[Arguments("co\u00ADop 1'2", "6 9")]
	[Arguments("", "")]
	[Arguments("   ", "3")]
	public void Ctrl_with_an_arrow_goes_to_the_beginning_of_the_next_word_and_back_by_the_same_ones(string text, string stops)
	{
		var (host, box) = With(text, 0);
		var expected = stops.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();

		Walk(host, box, VirtualKey.Right).ShouldBe(expected);

		Walk(host, box, VirtualKey.Left).ShouldBe(text.Length == 0 ? [] : [.. expected.SkipLast(1).Reverse(), 0]);
	}

	[Test]
	public void A_long_run_of_accents_is_gone_past_at_once()
	{
		var (host, box) = With("a" + new string('\u0301', 200_000) + " b", 0);
		Walk(host, box, VirtualKey.Right).ShouldBe([200_002, 200_003]);
		Walk(host, box, VirtualKey.Left).ShouldBe([200_002, 0]);
	}

	[Test]
	public void Half_a_character_is_never_left_behind()
	{
		foreach (var (key, left) in ((VirtualKey, string)[])[(VirtualKey.Back, "hi  yo"), (VirtualKey.Delete, "hi yo")])
		{
			var (host, box) = With("hi \U0001F600 yo", 4);
			Press(host, key, ModifierKeys.Control);
			box.Text.ShouldBe(left, key.ToString());
		}
	}

	[Test]
	public void Shift_as_well_selects_on_the_way_and_gives_it_up_on_the_way_back()
	{
		var (host, box) = With("hello big world", 0);
		var selected = new List<string>();
		foreach (var key in (VirtualKey[])[VirtualKey.Right, VirtualKey.Right, VirtualKey.Right, VirtualKey.Left, VirtualKey.Left, VirtualKey.Left])
		{
			Press(host, key, ModifierKeys.Control | ModifierKeys.Shift);
			selected.Add(box.Text.Substring(box.SelectionStart, box.SelectionLength));
		}
		selected.ShouldBe(["hello ", "hello big ", "hello big world", "hello big ", "hello ", ""]);
	}

	[Test]
	public void Shift_as_well_goes_from_the_end_of_the_selection_that_the_caret_is_at()
	{
		var (host, box) = With("hello big world", 15);
		var selected = new List<string>();
		foreach (var key in (VirtualKey[])[VirtualKey.Left, VirtualKey.Left, VirtualKey.Right, VirtualKey.Right])
		{
			Press(host, key, ModifierKeys.Control | ModifierKeys.Shift);
			selected.Add(box.Text.Substring(box.SelectionStart, box.SelectionLength));
		}
		selected.ShouldBe(["world", "big world", "world", ""]);
	}

	/// <summary>It collapses to the side that the caret goes to, and goes on from there only if that is in the middle of a word.</summary>
	[Test]
	[Arguments(0, 6, 0, 6)]
	[Arguments(0, 5, 0, 6)]
	[Arguments(6, 10, 6, 10)]
	[Arguments(6, 9, 6, 10)]
	[Arguments(2, 8, 0, 10)]
	[Arguments(7, 8, 6, 10)]
	[Arguments(10, 15, 10, 15)]
	public void A_selection_collapses(int start, int end, int left, int right)
	{
		foreach (var (key, expected) in ((VirtualKey, int)[])[(VirtualKey.Left, left), (VirtualKey.Right, right)])
		{
			var (host, box) = With("hello big world", start, end);
			Press(host, key, ModifierKeys.Control);
			(box.SelectionStart, box.SelectionLength).ShouldBe((expected, 0), key.ToString());
		}
	}

	[Test]
	[Arguments("hello big world", 9, "hello  world", 6, "hello bigworld", 9)]
	[Arguments("hello big world", 6, "big world", 0, "hello world", 6)]
	[Arguments("hello big world", 8, "hello g world", 6, "hello biworld", 8)]
	[Arguments("one,  two", 6, "onetwo", 3, "one,  ", 6)]
	[Arguments("one, two", 4, "one two", 3, "one,two", 4)]
	[Arguments("foo(bar)", 8, "foo(bar", 7, "foo(bar)", 8)]
	[Arguments("hello   ", 8, "", 0, "hello   ", 8)]
	[Arguments("hello", 0, "hello", 0, "", 0)]
	public void Ctrl_with_Backspace_or_Delete_deletes_as_far_as_an_arrow_would_go(string text, int caret, string back, int caretBack, string delete, int caretDelete)
	{
		foreach (var (key, left, at) in ((VirtualKey, string, int)[])[(VirtualKey.Back, back, caretBack), (VirtualKey.Delete, delete, caretDelete)])
		{
			var (host, box) = With(text, caret);
			Press(host, key, ModifierKeys.Control);
			(box.Text, box.SelectionStart, box.SelectionLength).ShouldBe((left, at, 0), key.ToString());
		}
	}

	/// <summary>WinUI deletes from where the selection starts, whatever is selected.</summary>
	[Test]
	[Arguments(6, 9, "big world", 0, "hello world", 6)]
	[Arguments(2, 8, "llo big world", 0, "hebig world", 2)]
	[Arguments(10, 15, "hello world", 6, "hello big ", 10)]
	public void Ctrl_with_Backspace_or_Delete_goes_from_where_a_selection_starts(int start, int end, string back, int caretBack, string delete, int caretDelete)
	{
		foreach (var (key, left, at) in ((VirtualKey, string, int)[])[(VirtualKey.Back, back, caretBack), (VirtualKey.Delete, delete, caretDelete)])
		{
			var (host, box) = With("hello big world", start, end);
			Press(host, key, ModifierKeys.Control);
			(box.Text, box.SelectionStart, box.SelectionLength).ShouldBe((left, at, 0), key.ToString());
		}
	}

	[Test]
	public void The_character_that_Windows_sends_with_Ctrl_and_Backspace_is_not_typed()
	{
		var (host, box) = With("hello big", 9);
		host.QueueKey(new KeyInput(VirtualKey.Back, true, false, ModifierKeys.Control, 0));
		host.QueueText("\u007F");
		host.Tick(0.016, 0f, Surface);
		box.Text.ShouldBe("hello ");
	}

	[Test]
	public void Without_Ctrl_it_is_a_letter_at_a_time()
	{
		var (host, box) = With("hello big world", 6);
		Press(host, VirtualKey.Right);
		box.SelectionStart.ShouldBe(7);
		Press(host, VirtualKey.Back);
		box.Text.ShouldBe("hello ig world");
		Press(host, VirtualKey.Delete);
		box.Text.ShouldBe("hello g world");
		Press(host, VirtualKey.Left);
		box.SelectionStart.ShouldBe(5);
	}

	private static List<int> Walk(UIHost host, TextBox box, VirtualKey key)
	{
		var stops = new List<int>();
		for (var before = -1; before != box.SelectionStart;)
		{
			before = box.SelectionStart;
			Press(host, key, ModifierKeys.Control);
			if (box.SelectionStart != before)
				stops.Add(box.SelectionStart);
		}
		return stops;
	}

	private static (UIHost Host, TextBox Box) With(string text, int start, int? end = null)
	{
		var host = new UIHost();
		var view = host.CreateRoot(UILayer.Default);
		var box = new TextBox { Width = 200f, Text = text };
		view.Root.Content = box;
		host.Tick(0.016, 0f, Surface);
		host.Focus.TrySetFocus(box, FocusState.Programmatic);
		box.Select(start, (end ?? start) - start);
		return (host, box);
	}

	private static void Press(UIHost host, VirtualKey key, ModifierKeys modifiers = ModifierKeys.None)
	{
		host.QueueKey(new KeyInput(key, true, false, modifiers, 0));
		host.Tick(0.016, 0f, Surface);
	}
}
