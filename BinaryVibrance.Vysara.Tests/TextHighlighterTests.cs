using System.Numerics;
using BinaryVibrance.Vysara.Animation;
using BinaryVibrance.Vysara.Composition;
using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Documents;
using BinaryVibrance.Vysara.Drawing;
using BinaryVibrance.Vysara.Extensions;
using BinaryVibrance.Vysara.Media;
using BinaryVibrance.Vysara.Media.Imaging;
using BinaryVibrance.Vysara.Rasterizer;
using BinaryVibrance.Vysara.Tests.Sample;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// <see cref="TextBlock.TextHighlighters"/> paint ranges of a text block's text in a colour of their own, as WinUI's do: the
/// glyphs lie where they lay without them, a later highlighter paints over an earlier one, a range stays on its letters as
/// the text round it changes, and changing one repaints with no layout, shaping or allocation.
/// </summary>
public sealed class TextHighlighterTests
{
	private const string Line = "It's your own warmth. The oil only carries it.";
	private const int Width = 240;
	private const int Height = 200;

	private static readonly HdrColor White = HdrColor.FromRgb(255, 255, 255);
	private static readonly HdrColor Orange = HdrColor.FromRgb(255, 144, 64);
	private static readonly HdrColor Blue = HdrColor.FromRgb(40, 80, 220);

	private static readonly TextRange Warmth = new(Line.IndexOf("warmth", StringComparison.Ordinal), "warmth".Length);

	private static TextHighlighter Highlighter(HdrColor? color, params ReadOnlySpan<TextRange> ranges)
	{
		var highlighter = new TextHighlighter { Foreground = color is { } c ? new SolidColorBrush(c) : null };
		foreach (var range in ranges)
			highlighter.Ranges.Add(range);
		return highlighter;
	}

	private static TextBlock Text(string text, params ReadOnlySpan<TextHighlighter> highlighters)
	{
		var block = new TextBlock { Text = text, FontSize = 24f, TextWrapping = TextWrapping.Wrap };
		foreach (var highlighter in highlighters)
			block.TextHighlighters.Add(highlighter);
		return block;
	}

	private static UIRoot Root(UIElement content) => new(new DrawListId(0)) { Content = content };

	private static OverlayVertex[] Draw(UIRoot root)
	{
		root.LayoutPass(new Size(Width, Height));
		return root.Render().Vertices.ToArray();
	}

	/// <summary>A letter for each character that is drawn, in order: which of the colours it is painted.</summary>
	private static string Painted(UIRoot root)
	{
		var vertices = Draw(root);
		return string.Concat(vertices.Chunk(4).Select(static quad =>
		{
			quad.ShouldAllBe(vertex => vertex.Color == quad[0].Color);
			return quad[0].Color == Orange.ToPremultiplied() ? 'o' : quad[0].Color == Blue.ToPremultiplied() ? 'b' : quad[0].Color == White.ToPremultiplied() ? '.' : '?';
		}));
	}

	private static string Painted(TextBlock text) => Painted(Root(text));

	[Test]
	public void Only_the_letters_of_its_ranges_are_painted_and_every_glyph_lies_where_it_lay()
	{
		var text = Text(Line, Highlighter(Orange, Warmth, new TextRange(0, 2)));
		var root = Root(text);

		Painted(root).ShouldBe("oo" + new string('.', "'syourown".Length) + "oooooo" + new string('.', ".Theoilonlycarriesit.".Length));
		var plain = Text(Line);
		Draw(root).Select(static vertex => (vertex.Position, vertex.Uv)).ShouldBe(Draw(Root(plain)).Select(static vertex => (vertex.Position, vertex.Uv)));
		text.DesiredSize.ShouldBe(plain.DesiredSize);
		text.Visual.Dump().ShouldContain(" highlight=0..2");
		root.Render().Commands.Length.ShouldBe(1);
	}

	private static LinearGradientBrush Gradient() => new()
	{
		StartPoint = new Point(0f, 0f),
		EndPoint = new Point(1f, 0f),
		GradientStops = { new GradientStop { Color = Orange }, new GradientStop { Color = Blue, Offset = 1f } },
	};

	/// <summary>A gradient is measured over the text block's box, as its foreground is.</summary>
	[Test]
	[Arguments(false)]
	[Arguments(true)]
	public void The_pixels_are_those_of_text_all_in_its_brush_inside_its_range_and_the_texts_own_outside_it(bool isGradient)
	{
		var each = FontAtlas.Default.MeasureWidth("o") * 24f;
		var (highlighted, own, inBrush) = (Text("ooo", new TextHighlighter { Foreground = Paint(), Ranges = { new TextRange(1, 1) } }), Text("ooo"), Text("ooo"));
		inBrush.Foreground = Paint();
		var (mixed, outside, inside) = (Rasterize(highlighted), Rasterize(own), Rasterize(inBrush));
		var isInked = false;
		for (var y = 0; y < Height; y++)
		{
			for (var x = 0; x < Width; x++)
			{
				var middle = x + 0.5f;
				// Not within a pixel of where one letter's room meets the next's
				if (MathF.Abs(middle - each) < 1f || MathF.Abs(middle - each * 2f) < 1f)
					continue;
				var isHighlighted = middle > each && middle < each * 2f;
				Vector4.Distance(mixed.ReadLinear(x, y), (isHighlighted ? inside : outside).ReadLinear(x, y)).ShouldBeLessThan(1e-5f);
				isInked |= isHighlighted && mixed.ReadLinear(x, y).W > 0.9f;
			}
		}
		isInked.ShouldBeTrue();

		Brush Paint() => isGradient ? Gradient() : new SolidColorBrush(Orange);

		static SoftwareRasterizer Rasterize(TextBlock text)
		{
			var root = Root(text);
			root.LayoutPass(new Size(Width, Height));
			var rasterizer = new SoftwareRasterizer(Width, Height);
			rasterizer.Render(root.Render());
			return rasterizer;
		}
	}

	/// <summary>A line that is typed out: the range is given once, for the whole of it.</summary>
	[Test]
	public void A_range_stays_on_its_letters_while_the_text_comes_a_letter_at_a_time()
	{
		var text = Text("", Highlighter(Orange, Warmth));
		var root = Root(text);
		var whole = string.Concat(Line.Select((letter, i) => (letter, i)).Where(static at => at.letter != ' ').Select(static at => at.i >= Warmth.StartIndex && at.i < Warmth.StartIndex + Warmth.Length ? 'o' : '.'));
		for (var length = 0; length <= Line.Length; length++)
		{
			text.Text = Line[..length];
			Painted(root).ShouldBe(whole[..text.Text.Count(static letter => letter != ' ')], text.Text);
		}
	}

	[Test]
	[Arguments(2, 3, "..bbbo..")]
	[Arguments(0, 8, "bbbbbbbb")]
	[Arguments(3, 1, "..oboo..")]
	[Arguments(4, 3, "..oobbb.")]
	[Arguments(2, 4, "..bbbb..")]
	[Arguments(1, 3, ".bbboo..")]
	[Arguments(7, 1, "..oooo.b")]
	[Arguments(6, 2, "..oooobb")]
	public void Where_two_meet_the_later_one_paints(int start, int length, string expected)
	{
		var (under, over) = (new TextRange(2, 4), new TextRange(start, length));
		Painted(Text("abcdefgh", Highlighter(Orange, under), Highlighter(Blue, over))).ShouldBe(expected);

		var both = Text("abcdefgh", Highlighter(Orange, over, under));
		both.TextHighlighters.Insert(0, Highlighter(Blue, new TextRange(0, 8)));
		Painted(both).ShouldBe(string.Concat(Enumerable.Range(0, 8).Select(i => (i >= 2 && i < 6) || (i >= start && i < start + length) ? 'o' : 'b')));
	}

	[Test]
	public void Many_ranges_come_to_what_painting_them_one_by_one_would()
	{
		var random = new Random(7);
		const int letters = 30;
		for (var round = 0; round < 200; round++)
		{
			var (block, expected) = (Text(new string('x', letters)), new string('.', letters).ToCharArray());
			block.TextWrapping = TextWrapping.NoWrap;
			for (var i = 0; i < 6; i++)
			{
				var (start, length, isOrange) = (random.Next(-4, letters + 4), random.Next(-2, 12), random.Next(2) == 0);
				block.TextHighlighters.Add(Highlighter(isOrange ? Orange : Blue, new TextRange(start, length)));
				for (var at = Math.Max(0, start); at < Math.Min(letters, start + length); at++)
					expected[at] = isOrange ? 'o' : 'b';
			}
			Painted(block).ShouldBe(new string(expected));
		}
	}

	[Test]
	[Arguments(6, 10, "......oo")]
	[Arguments(8, 4, "........")]
	[Arguments(-2, 4, "oo......")]
	[Arguments(3, 0, "........")]
	[Arguments(3, -2, "........")]
	[Arguments(5, int.MaxValue, ".....ooo")]
	[Arguments(-1, int.MinValue, "........")]
	public void What_reaches_past_the_text_is_ignored(int start, int length, string expected) =>
		Painted(Text("abcdefgh", Highlighter(Orange, new TextRange(start, length)))).ShouldBe(expected);

	[Test]
	public void One_with_no_foreground_leaves_what_is_under_it()
	{
		var text = Text("abcd", Highlighter(Orange, new TextRange(0, 2)), Highlighter(null, new TextRange(0, 4)));
		Painted(text).ShouldBe("oo..");
	}

	[Test]
	public void The_ellipsis_of_a_text_cut_short_is_painted_as_the_last_letter_kept()
	{
		var text = new TextBlock { Text = "abcdefghijklmnopqrstuvwxyz", FontSize = 24f, TextTrimming = TextTrimming.CharacterEllipsis };
		text.TextHighlighters.Add(Highlighter(Orange, new TextRange(2, 24)));
		var painted = Painted(text);
		painted.Length.ShouldBeLessThan(26);
		painted.ShouldBe(".." + new string('o', painted.Length - 2));

		// Cut after a word, where there is a space between the last letter kept and what is left out
		var word = new TextBlock { Text = "warmth carries", FontSize = 24f, TextTrimming = TextTrimming.CharacterEllipsis };
		word.Width = FontAtlas.Default.MeasureWidth("warmth…") * 24f + 1f;
		word.TextHighlighters.Add(Highlighter(Orange, new TextRange(0, "warmth".Length)));
		Painted(word).ShouldBe("ooooooo");
	}

	[Test]
	public void An_outline_and_a_shadow_stay_the_texts_own()
	{
		var text = Text("ab", Highlighter(Orange, new TextRange(0, 1)));
		TextEffects.SetOutlineThickness(text, 0.08f);
		TextEffects.SetOutlineBrush(text, new SolidColorBrush(Blue));
		TextEffects.SetShadowBrush(text, new SolidColorBrush(Blue));
		Painted(text).ShouldBe("bbbbo.");
	}

	[Test]
	public void An_image_brush_throws()
	{
		var image = new ImageBrush { ImageSource = BitmapSource.FromRgba8(1, 1, new byte[4]) };
		Should.Throw<ArgumentException>(() => new TextHighlighter { Foreground = image });
	}

	[Test]
	public void Changing_what_is_highlighted_repaints_with_no_layout_shaping_or_allocation()
	{
		var brushes = (SolidColorBrush[])[new SolidColorBrush(Orange), new SolidColorBrush(Blue)];
		var highlighter = new TextHighlighter { Foreground = brushes[0], Ranges = { Warmth, new TextRange(0, 2) } };
		var other = Highlighter(Blue, new TextRange(3, 5));
		var text = Text(Line, highlighter);
		var host = new UIHost();
		var shaper = new ShapedRunCacheTests.CountingShaper();
		var root = host.CreateRoot(UILayer.Default).Root;
		(root.Font, root.Content) = (ShapedRunCacheTests.StandaloneAtlas(shaper), text);
		host.Tick(0, 0f, new Vector2(Width, Height));
		host.Render();
		var (content, shapes, measures) = (text.Visual.Content, shaper.Shapes, shaper.Measures);

		foreach (var change in (Action[])[
			() => highlighter.Ranges[1] = new TextRange(1, 3), () => highlighter.Foreground = brushes[1], () => brushes[1].Color = Orange,
			() => text.TextHighlighters.Add(other), () => other.Ranges.Clear(), () => text.TextHighlighters[1] = Highlighter(Blue, new TextRange(4, 3)), () => text.TextHighlighters.Clear()])
		{
			var (version, before) = (text.Visual.Version, host.DrawLists[0].Data.Vertices.ToArray());
			change();
			text.MeasureDirty.ShouldBeFalse();
			text.ArrangeDirty.ShouldBeFalse();
			text.Visual.Version.ShouldNotBe(version);
			host.Tick(0.1, 0.1f, new Vector2(Width, Height));
			host.Render();
			host.DrawLists[0].Data.Vertices.ToArray().ShouldNotBe(before);
		}
		text.TextHighlighters.Add(highlighter);

		for (var i = 0; i < 16; i++)
			Frame(i);
		Allocations.ShouldAllocateNothing(() =>
		{
			for (var i = 0; i < 64; i++)
				Frame(i);
		});
		text.Visual.Content.ShouldBeSameAs(content);
		(shaper.Shapes, shaper.Measures).ShouldBe((shapes, measures));

		void Frame(int i)
		{
			highlighter.Ranges[1] = new TextRange(i % 5, 2);
			highlighter.Foreground = brushes[i % 2];
			host.Tick(1.0 / 60.0, 0f, new Vector2(Width, Height));
			host.Render();
		}
	}

	[Test]
	public void A_highlighter_and_its_brush_are_listened_to_only_from_a_live_tree()
	{
		var brush = new SolidColorBrush(Orange);
		var highlighter = new TextHighlighter { Foreground = brush, Ranges = { new TextRange(0, 1) } };
		var (first, second) = (Text("ab", highlighter), Text("cd", highlighter));
		(highlighter.ListenerCount, brush.ListenerCount).ShouldBe((0, 0));

		var panel = new StackPanel();
		var root = Root(panel);
		panel.Children.Add(first);
		panel.Children.Add(second);
		(highlighter.ListenerCount, brush.ListenerCount).ShouldBe((2, 1));
		Painted(root).ShouldBe("o.o.");

		var next = new SolidColorBrush(Blue);
		highlighter.Foreground = next;
		(brush.ListenerCount, next.ListenerCount).ShouldBe((0, 1));
		Painted(root).ShouldBe("b.b.");

		panel.Children.Remove(first);
		(highlighter.ListenerCount, next.ListenerCount).ShouldBe((1, 1));
		second.TextHighlighters.RemoveAt(0);
		(highlighter.ListenerCount, next.ListenerCount).ShouldBe((0, 0));
		Painted(root).ShouldBe("..");

		// What changes while nothing is listening is there when the text comes back
		highlighter.Ranges[0] = new TextRange(1, 1);
		panel.Children.Add(first);
		Painted(root).ShouldBe("...b");
	}

	[Test]
	public void A_highlighter_that_is_put_in_anothers_place_or_cleared_away_is_listened_to_no_more()
	{
		var (first, second) = (Highlighter(Orange, new TextRange(0, 1)), Highlighter(Blue, new TextRange(1, 1)));
		var text = Text("ab", first);
		var root = Root(text);
		text.TextHighlighters[0] = second;
		(first.ListenerCount, second.ListenerCount).ShouldBe((0, 1));
		Painted(root).ShouldBe(".b");

		// There twice, and taken away once
		text.TextHighlighters.Add(second);
		text.TextHighlighters.RemoveAt(0);
		second.Ranges[0] = new TextRange(0, 1);
		Painted(root).ShouldBe("b.");

		text.TextHighlighters.Clear();
		second.ListenerCount.ShouldBe(0);
		Painted(root).ShouldBe("..");
	}

	/// <summary>Writes from right to left, with a glyph for every two characters.</summary>
	private sealed class PairShaper : ITextShaper
	{
		public float Shape(ReadOnlySpan<char> text, IGlyphSource source, FontFeatureSet features, List<ShapedGlyph> output)
		{
			var pen = 0f;
			for (var i = (text.Length - 1) / 2 * 2; i >= 0; i -= 2)
			{
				if (source.TryGetGlyph(text[i], out var glyph))
					output.Add(new ShapedGlyph(glyph, pen, 0f, 0f, i));
				pen += source.Advance(text[i]);
			}
			return pen;
		}

		public float Measure(ReadOnlySpan<char> text, IGlyphSource source, FontFeatureSet features) => Shape(text, source, features, []);
	}

	[Test]
	[Arguments(2, 1, ".o.")]
	[Arguments(3, 1, "...")]
	[Arguments(3, 2, "o..")]
	[Arguments(0, 3, ".oo")]
	public void A_glyph_is_painted_as_the_first_of_its_characters_whichever_way_they_are_written(int start, int length, string expected)
	{
		var root = Root(Text("abcdef", Highlighter(Orange, new TextRange(start, length))));
		root.Font = ShapedRunCacheTests.StandaloneAtlas(new PairShaper());
		Painted(root).ShouldBe(expected);
	}

	[Test]
	public void A_view_can_write_one_in_xaml_and_paint_it_with_a_brush_from_its_resources()
	{
		var view = new TextHighlighterView();
		view.InitializeComponent();
		Painted(Root(view.Root)).ShouldBe("....oo.b");

		var cold = view.Root.Resources!["Cold"].ShouldBeOfType<SolidColorBrush>();
		view.Line.TextHighlighters[1].Foreground.ShouldBeSameAs(cold);
		view.Root.Resources["ColdMark"].ShouldBeOfType<TextHighlighter>().Foreground.ShouldBeSameAs(cold);
	}

	/// <summary>The clock alone moves here, so nothing but the animation can have painted.</summary>
	[Test]
	public void A_storyboard_on_a_named_one_repaints_with_no_layout_or_allocation()
	{
		var view = new TextHighlighterView();
		view.InitializeComponent();
		var host = new UIHost();
		host.CreateRoot(UILayer.Default).Root.Content = view.Root;
		host.Tick(0, 0f, new Vector2(Width, Height));
		host.Render();
		VisualStateManager.GoToState(view.Host, "Cooled", useTransitions: true).ShouldBeTrue();

		for (var i = 0; i < 4; i++)
		{
			var before = host.DrawLists[0].Data.Vertices.ToArray();
			Frame();
			view.Line.MeasureDirty.ShouldBeFalse();
			view.Line.ArrangeDirty.ShouldBeFalse();
			host.DrawLists[0].Data.Vertices.ToArray().ShouldNotBe(before);
		}
		Allocations.ShouldAllocateNothing(Frame);

		void Frame()
		{
			host.Clock.Advance(0.05);
			host.Render();
		}
	}

	/// <summary>A whole faded once: the letters of a range no more or less than the rest, over an outline or not.</summary>
	[Test]
	[Arguments(false, false)]
	[Arguments(true, false)]
	[Arguments(false, true)]
	[Arguments(true, true)]
	public void Faded_text_is_the_picture_of_the_whole_text_faded(bool isGradient, bool isOutlined)
	{
		var (whole, faded) = (Rasterize(1f), Rasterize(0.5f));
		var isInked = false;
		for (var y = 0; y < Height; y++)
		{
			for (var x = 0; x < Width; x++)
			{
				Vector4.Distance(whole.ReadLinear(x, y) * 0.5f, faded.ReadLinear(x, y)).ShouldBeLessThan(1e-3f);
				isInked |= whole.ReadLinear(x, y).W > 0.9f;
			}
		}
		isInked.ShouldBeTrue();

		SoftwareRasterizer Rasterize(float opacity)
		{
			var text = Text("warmth", new TextHighlighter { Foreground = isGradient ? Gradient() : new SolidColorBrush(Orange), Ranges = { new TextRange(1, 3) } });
			text.Opacity = opacity;
			if (isOutlined)
			{
				TextEffects.SetOutlineThickness(text, 0.08f);
				TextEffects.SetOutlineBrush(text, new SolidColorBrush(Blue));
			}
			var root = Root(text);
			root.LayoutPass(new Size(Width, Height));
			var rasterizer = new SoftwareRasterizer(Width, Height);
			rasterizer.Render(root.Render());
			return rasterizer;
		}
	}

	[Test]
	public void Typing_a_line_out_while_its_ranges_and_brushes_change_allocates_nothing()
	{
		var typed = Enumerable.Range(0, Line.Length + 1).Select(static length => Line[..length]).ToArray();
		var solid = new SolidColorBrush(Orange);
		var (gradient, moving) = (new TextHighlighter { Foreground = Gradient(), Ranges = { Warmth } }, new TextHighlighter { Foreground = solid, Ranges = { new TextRange(0, 3) } });
		var text = Text("", gradient, moving);
		var host = new UIHost();
		host.CreateRoot(UILayer.Default).Root.Content = text;
		TypeOut();
		Allocations.ShouldAllocateNothing(TypeOut);

		void TypeOut()
		{
			for (var i = 0; i < typed.Length; i++)
			{
				text.Text = typed[i];
				moving.Ranges[0] = new TextRange(i % 7, 3);
				solid.Color = i % 2 == 0 ? Orange : Blue;
				gradient.Foreground!.Opacity = i % 2 == 0 ? 1f : 0.5f;
				host.Tick(1.0 / 60.0, 0f, new Vector2(Width, Height));
				host.Render();
			}
		}
	}

	/// <summary>What a compositor of another engine reads to see that a run changed.</summary>
	[Test]
	public void A_runs_version_moves_with_every_change_to_its_highlights_and_with_nothing_else()
	{
		var run = new GlyphRunContent("abcd", 24f, new CompositionColorBrush(White));
		var (brush, other) = (new CompositionColorBrush(Orange), new CompositionColorBrush(Orange));
		foreach (var highlights in (GlyphHighlight[][])[
			[new(0, 2, brush)], [new(0, 3, brush)], [new(1, 3, brush)], [new(1, 3, other)], [new(1, 3, null)], [new(1, 3, null), new(3, 4, brush)], []])
		{
			var version = run.Version;
			run.UpdateHighlights(highlights);
			run.Version.ShouldNotBe(version);
			run.Highlights.ShouldBe(highlights);

			version = run.Version;
			run.UpdateHighlights([.. highlights]);
			run.Version.ShouldBe(version);
		}
	}

	[Test]
	public void A_run_refuses_highlights_that_are_not_in_order_and_apart()
	{
		var run = new GlyphRunContent("abcd", 24f, new CompositionColorBrush(White));
		var brush = new CompositionColorBrush(Orange);
		run.UpdateHighlights([new GlyphHighlight(0, 2, brush), new GlyphHighlight(2, 3, null)]);
		var version = run.Version;

		Should.Throw<ArgumentException>(() => run.UpdateHighlights([new GlyphHighlight(0, 2, brush), new GlyphHighlight(1, 3, brush)]));
		Should.Throw<ArgumentException>(() => run.UpdateHighlights([new GlyphHighlight(2, 2, brush)]));
		Should.Throw<ArgumentException>(() => run.UpdateHighlights([new GlyphHighlight(-1, 2, brush)]));
		(run.Highlights.Count, run.Version).ShouldBe((2, version));
	}
}
