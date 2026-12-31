using System.Numerics;
using BinaryVibrance.Vysara.Animation;
using BinaryVibrance.Vysara.Composition;
using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Documents;
using BinaryVibrance.Vysara.Drawing;
using BinaryVibrance.Vysara.Extensions;
using BinaryVibrance.Vysara.Media;
using BinaryVibrance.Vysara.Rasterizer;
using BinaryVibrance.Vysara.Tests.Sample;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// <c>vysara:TextEffects.Transformer</c>: each glyph of a text block is drawn as its <see cref="TextTransformer"/> says,
/// moved, scaled, turned, faded, softened or in another colour, any number of times, over a layout that stays as it was. A
/// change in one repaints with no layout, shaping or allocation. <see cref="TextEffects.GetCharacterRect"/> says where the
/// characters were laid out.
/// </summary>
public sealed class TextTransformerTests
{
	private const int Width = 240;
	private const int Height = 120;
	private const float FontSize = 20f;

	private static readonly HdrColor White = HdrColor.FromRgb(255, 255, 255);
	private static readonly HdrColor Orange = HdrColor.FromRgb(255, 144, 64);
	private static readonly HdrColor Blue = HdrColor.FromRgb(40, 80, 220);

	private delegate void Drawing(in GlyphPlacement glyph, List<GlyphAppearance> appearances);

	private sealed class Transformer(Drawing drawing) : TextTransformer
	{
		public override void Transform(in GlyphPlacement glyph, List<GlyphAppearance> appearances) => drawing(glyph, appearances);

		public void Change() => Invalidate();
	}

	/// <summary>One that draws every glyph once for each of <paramref name="appearances"/>.</summary>
	private static Transformer Each(params GlyphAppearance[] appearances) => new((in GlyphPlacement _, List<GlyphAppearance> all) => all.AddRange(appearances));

	private static TextBlock Text(string text, TextTransformer? transformer = null)
	{
		var block = new TextBlock { Text = text, FontSize = FontSize };
		TextEffects.SetTransformer(block, transformer);
		return block;
	}

	private static TextBlock WithEffects(TextBlock text)
	{
		TextEffects.SetOutlineThickness(text, 0.08f);
		TextEffects.SetOutlineBrush(text, new SolidColorBrush(Blue));
		TextEffects.SetShadowBrush(text, new SolidColorBrush(Blue));
		TextEffects.SetShadowOffset(text, new Point(0.1f, 0.05f));
		TextEffects.SetShadowSoftness(text, 0.1f);
		return text;
	}

	private static UIRoot Root(UIElement content) => new(new DrawListId(0)) { Content = content };

	private static OverlayVertex[] Draw(UIRoot root)
	{
		root.LayoutPass(new Size(Width, Height));
		return root.Render().Vertices.ToArray();
	}

	private static OverlayVertex[] Draw(TextBlock text) => Draw(Root(text));

	private static LinearGradientBrush Gradient() => new()
	{
		StartPoint = new Point(0f, 0f),
		EndPoint = new Point(1f, 0f),
		GradientStops = { new GradientStop { Color = Orange }, new GradientStop { Color = Blue, Offset = 1f } },
	};

	/// <summary>Whatever else the text has: lines that wrap and are centred, an outline and a shadow, a gradient, highlights.</summary>
	[Test]
	public void One_that_changes_nothing_draws_what_is_drawn_without_one()
	{
		var plain = Draw(Everything(null));
		plain.Length.ShouldBeGreaterThan(0);
		Draw(Everything(Each(new GlyphAppearance()))).ShouldBe(plain);

		static TextBlock Everything(TextTransformer? transformer)
		{
			var text = WithEffects(Text("It's your own warmth. The oil only carries it.", transformer));
			(text.TextWrapping, text.TextAlignment, text.Foreground) = (TextWrapping.Wrap, TextAlignment.Center, Gradient());
			text.TextHighlighters.Add(new TextHighlighter { Foreground = new SolidColorBrush(Orange), Ranges = { new TextRange(14, 6) } });
			return text;
		}
	}

	[Test]
	public void It_is_told_which_glyph_it_is_and_where_it_was_laid_out()
	{
		var asked = new List<GlyphPlacement>();
		var text = Text("ab c\nd", new Transformer((in GlyphPlacement glyph, List<GlyphAppearance> _) => asked.Add(glyph)));
		Draw(text).ShouldBeEmpty();

		asked.Select(static glyph => (glyph.Index, glyph.Line, glyph.FontSize)).ShouldBe([(0, 0, FontSize), (1, 0, FontSize), (3, 0, FontSize), (5, 1, FontSize)]);
		var quads = Draw(Text("ab c\nd")).Chunk(4).ToArray();
		var font = FontAtlas.Default;
		for (var i = 0; i < quads.Length; i++)
		{
			asked[i].Origin.X.ShouldBe((quads[i][0].Position.X + quads[i][1].Position.X) / 2f, 1e-3f);
			asked[i].Origin.Y.ShouldBe((asked[i].Line * font.LineHeight - font.Ascender) * FontSize, 1e-3f);
		}
	}

	[Test]
	public void The_ellipsis_of_a_text_cut_short_goes_with_the_last_letter_kept()
	{
		var asked = new List<int>();
		var text = Text("warmth carries", new Transformer((in GlyphPlacement glyph, List<GlyphAppearance> _) => asked.Add(glyph.Index)));
		text.TextTrimming = TextTrimming.CharacterEllipsis;
		text.Width = FontAtlas.Default.MeasureWidth("warmth…") * FontSize + 1f;
		Draw(text);
		asked.ShouldBe([0, 1, 2, 3, 4, 5, 5]);
	}

	/// <summary>To the bit, so that what goes by where a glyph lies, such as noise, does the same to all of it.</summary>
	[Test]
	public void A_glyphs_shadow_and_its_outline_are_told_the_very_origin_that_it_is()
	{
		var origins = new Dictionary<int, List<Vector2>>();
		var text = WithEffects(Text("It's your own warmth. The oil only carries it.", new Transformer((in GlyphPlacement glyph, List<GlyphAppearance> _) =>
		{
			if (!origins.TryGetValue(glyph.Index, out var told))
				origins[glyph.Index] = told = [];
			told.Add(glyph.Origin);
		})));
		// To add the shadow's offset to these places and take it off again rounds, for several of the letters
		(text.FontSize, text.TextAlignment) = (18f, TextAlignment.Center);
		Draw(text);

		origins.Count.ShouldBe(38);
		foreach (var (index, told) in origins)
			told.ShouldBe([told[0], told[0], told[0]], $"glyph {index}");
	}

	/// <summary>The shadow and the outline of a glyph go where it goes, the shadow still lying the same way from it. A scale
	/// below 0 mirrors it. Its edge is a pixel wide where it is stretched the least.</summary>
	[Test]
	[Arguments(2f)]
	[Arguments(-2f)]
	public void A_glyph_is_scaled_and_turned_about_its_origin_and_then_moved_with_its_outline_and_its_shadow(float across)
	{
		var moved = new GlyphAppearance { Offset = new Vector2(0.25f, -0.15f), Scale = new Vector2(across, 0.5f), Rotation = 90f };
		var before = Draw(WithEffects(Text("a")));
		var origins = new List<Vector2>();
		var after = Draw(WithEffects(Text("a", new Transformer((in GlyphPlacement glyph, List<GlyphAppearance> all) =>
		{
			origins.Add(glyph.Origin);
			all.Add(moved);
		}))));

		after.Length.ShouldBe(3 * 4);
		origins.Count.ShouldBe(3); // once for each layer, the same each time
		origins.ShouldAllBe(origin => origin == origins[0]);
		for (var i = 0; i < after.Length; i++)
		{
			var shadow = i < 4 ? new Vector2(0.1f, 0.05f) * FontSize : Vector2.Zero;
			var from = before[i].Position - shadow - origins[0];
			// Clockwise, y being down: what was to the right is below
			var to = origins[0] + new Vector2(-from.Y * 0.5f, from.X * across) + moved.Offset * FontSize + shadow;
			Vector2.Distance(after[i].Position, to).ShouldBeLessThan(1e-3f);
			after[i].Uv.ShouldBe(before[i].Uv);
			after[i].Custom.X.ShouldBe(before[i].Custom.X * 0.5f, 1e-3f);
		}
	}

	[Test]
	public void A_glyph_is_drawn_as_many_times_as_it_says_in_one_draw()
	{
		var text = Text("abc", new Transformer((in GlyphPlacement glyph, List<GlyphAppearance> all) =>
		{
			for (var i = 0; i < glyph.Index; i++)
				all.Add(new GlyphAppearance { Offset = new Vector2(i, 0f) });
		}));
		var root = Root(text);
		Draw(root).Length.ShouldBe((0 + 1 + 2) * 4);
		root.Render().Commands.Length.ShouldBe(1);
	}

	/// <summary>Text comes a letter at a time by drawing those that haven't come not at all, over the layout of the whole.</summary>
	[Test]
	public void The_layout_is_that_of_the_whole_text_however_little_of_it_is_drawn()
	{
		var text = Text("your own warmth", Each());
		Draw(text).ShouldBeEmpty();
		var plain = Text("your own warmth");
		Draw(plain);
		text.DesiredSize.ShouldBe(plain.DesiredSize);
	}

	[Test]
	public void What_has_no_size_or_no_opacity_or_is_nowhere_is_not_drawn()
	{
		foreach (var nothing in (GlyphAppearance[])[
			default,
			new GlyphAppearance { Opacity = 0f },
			new GlyphAppearance { Opacity = -1f },
			new GlyphAppearance { Opacity = float.NaN },
			new GlyphAppearance { Scale = Vector2.Zero },
			new GlyphAppearance { Scale = new Vector2(1f, 0f) },
			new GlyphAppearance { Scale = new Vector2(float.NaN, 1f) },
			new GlyphAppearance { Rotation = float.NaN },
			new GlyphAppearance { Offset = new Vector2(0f, float.PositiveInfinity) }])
			Draw(WithEffects(Text("a", Each(nothing)))).ShouldBeEmpty(nothing.ToString());
	}

	[Test]
	public void It_paints_a_glyph_in_its_own_colour_over_a_highlighter_and_fades_all_of_it()
	{
		var text = WithEffects(Text("ab", new Transformer(static (in GlyphPlacement glyph, List<GlyphAppearance> all) =>
			all.Add(new GlyphAppearance { Opacity = 0.5f, Color = glyph.Index == 0 ? White : null }))));
		text.TextHighlighters.Add(new TextHighlighter { Foreground = new SolidColorBrush(Orange), Ranges = { new TextRange(0, 2) } });

		var colors = Draw(text).Chunk(4).Select(static quad => quad[0].Color.ToVector4()).ToArray();
		var (white, blue, orange) = (White.ToPremultiplied(0.5f).ToVector4(), Blue.ToPremultiplied(0.5f).ToVector4(), Orange.ToPremultiplied(0.5f).ToVector4());
		colors.Length.ShouldBe(6);
		foreach (var (color, expected) in colors.Zip([blue, blue, blue, blue, white, orange])) // two shadows, two outlines, two glyphs
			Vector4.Distance(color, expected).ShouldBeLessThan(1e-3f);
	}

	/// <summary>A gradient is measured where the text was laid out, so a glyph that moves keeps its colours.</summary>
	[Test]
	public void A_glyph_that_moves_keeps_its_part_of_a_gradient()
	{
		var (still, moved) = (Text("abc"), Text("abc", Each(new GlyphAppearance { Offset = new Vector2(1.5f, 0f), Opacity = 0.5f })));
		(still.Foreground, moved.Foreground) = (Gradient(), Gradient());
		foreach (var (at, was) in Draw(moved).Zip(Draw(still)))
		{
			at.Position.X.ShouldBe(was.Position.X + 1.5f * FontSize, 1e-3f);
			Vector4.Distance(at.Color.ToVector4(), was.Color.ToVector4() * 0.5f).ShouldBeLessThan(1e-3f);
		}
	}

	/// <summary>The edge's ramp in the atlas's distance range: one surface pixel at whatever size the glyph lands.</summary>
	[Test]
	public void The_edge_of_a_glyph_that_is_scaled_stays_a_pixel_wide()
	{
		var range = Draw(Text("a"))[0].Custom.X;
		Draw(Text("a", Each(new GlyphAppearance { Scale = new Vector2(3f), Rotation = 30f })))[0].Custom.X.ShouldBe(3f * range, 1e-3f);
	}

	/// <summary>What can't be drawn as it was laid out may be drawn as it is transformed: the outline of text that is too small
	/// for its field to hold one, where a glyph is made larger.</summary>
	[Test]
	public void Text_too_small_for_its_outline_has_one_where_it_is_scaled_up()
	{
		Quads(1f).ShouldBe(2); // the shadow and the glyph
		Quads(10f).ShouldBe(3);

		static int Quads(float scale)
		{
			var text = WithEffects(Text("a", Each(new GlyphAppearance { Scale = new Vector2(scale) })));
			text.FontSize = 2f;
			return Draw(text).Length / 4;
		}
	}

	/// <summary>A run made by hand can have no paint, and its transformer still give a glyph one.</summary>
	[Test]
	public void A_colour_of_its_own_paints_a_glyph_of_a_run_that_has_none()
	{
		var content = new GlyphRunContent("ab", FontSize, null)
		{
			Transformer = new Transformer(static (in GlyphPlacement glyph, List<GlyphAppearance> all) => all.Add(new GlyphAppearance { Color = glyph.Index == 1 ? Orange : null })),
		};
		var painted = Composite(content);
		painted.Length.ShouldBe(4);
		painted.ShouldAllBe(static vertex => vertex.Color == Orange.ToPremultiplied(1f));
		painted[0].Position.X.ShouldBe(Draw(Text("ab"))[4].Position.X, 1e-3f);
	}

	private static OverlayVertex[] Composite(GlyphRunContent content)
	{
		var root = new RootVisual { SurfaceSize = new Vector2(Width, Height) };
		root.Add(new SpriteVisual { Content = content });
		var compositor = new DrawListCompositor();
		compositor.Composite(root, new DrawListId(0));
		return compositor.LastDraw(new DrawListId(0)).Vertices.ToArray();
	}

	[Test]
	public void Softness_is_in_em_adds_to_a_shadows_and_is_clamped_to_the_field()
	{
		var field = FontAtlas.Default.DistanceRangeEm;
		Softness(0.09f).ShouldBe([0.19f / field, 0.09f / field, 0.09f / field], 1e-4f);
		Softness(-1f).ShouldBe([0.1f / field, 0f, 0f], 1e-4f);
		Softness(float.NaN).ShouldBe([0.1f / field, 0f, 0f], 1e-4f);
		// The outline has moved its edge out, so there is less of the field left for it to fade across
		Softness(100f).ShouldBe([1f, 1f - 2f * 0.08f / field, 1f], 1e-4f);

		static float[] Softness(float softness) =>
			[.. Draw(WithEffects(Text("a", Each(new GlyphAppearance { Softness = softness })))).Chunk(4).Select(static quad => quad[0].Custom.Z)];
	}

	/// <summary><c>TextEffects</c> refuses such a softness, but a run made by hand takes it.</summary>
	[Test]
	[Arguments(-0.1f)]
	[Arguments(float.NaN)]
	public void A_runs_shadow_that_is_less_than_sharp_is_sharp(float softness)
	{
		var shadow = Composite(new GlyphRunContent("a", FontSize, null) { ShadowBrush = new CompositionColorBrush(Blue), ShadowSoftness = softness });
		shadow.Length.ShouldBe(4);
		shadow.ShouldAllBe(static vertex => vertex.Custom.Z == 0f);
	}

	/// <summary>A soft glyph is fainter inside its edge and reaches past it, and never as far as the end of its quad.</summary>
	[Test]
	public void A_soft_glyph_spreads_out_and_ends_before_its_quad_does()
	{
		var (sharp, soft) = (Rasterize(default), Rasterize(0.25f));
		var (spread, fainter) = (0, 0);
		for (var y = 0; y < Height; y++)
		{
			for (var x = 0; x < Width; x++)
			{
				var (was, now) = (sharp.Pixels.ReadLinear(x, y).W, soft.Pixels.ReadLinear(x, y).W);
				spread += was == 0f && now > 0.02f ? 1 : 0;
				fainter += was > 0.99f && now < 0.98f ? 1 : 0;
			}
		}
		(spread, fainter).ShouldSatisfyAllConditions(static at => at.Item1.ShouldBeGreaterThan(50), static at => at.Item2.ShouldBeGreaterThan(20));

		var (left, top, right, bottom) = ((int)soft.Quad[0].Position.X, (int)soft.Quad[0].Position.Y, (int)soft.Quad[2].Position.X, (int)soft.Quad[2].Position.Y);
		for (var x = left; x <= right; x++)
			(soft.Pixels.ReadLinear(x, top).W, soft.Pixels.ReadLinear(x, bottom).W).ShouldBe((0f, 0f));

		static (SoftwareRasterizer Pixels, OverlayVertex[] Quad) Rasterize(float softness)
		{
			var text = Text("o", Each(new GlyphAppearance { Softness = softness, Offset = new Vector2(0.5f, 0f) }));
			text.FontSize = 60f;
			var root = Root(text);
			root.LayoutPass(new Size(Width, Height));
			var draw = root.Render();
			var rasterizer = new SoftwareRasterizer(Width, Height);
			rasterizer.Render(draw);
			return (rasterizer, draw.Vertices.ToArray());
		}
	}

	/// <summary>Drawn over itself, a glyph would show through where the element is faded, so the run fades as one, in a layer
	/// that reaches to wherever its glyphs have gone.</summary>
	[Test]
	public void A_faded_text_block_fades_as_one()
	{
		var away = new GlyphAppearance { Offset = new Vector2(5f, 3f) };
		var (whole, faded) = (Ink(1f), Ink(0.5f));
		whole.Most.ShouldBe(1f, 0.01f);
		faded.Most.ShouldBe(0.5f, 0.01f);
		faded.All.ShouldBe(whole.All / 2f, 0.01f * whole.All);

		(float Most, float All) Ink(float opacity)
		{
			var text = Text("a", Each(away, away));
			text.Opacity = opacity;
			var root = Root(text);
			root.LayoutPass(new Size(Width, Height));
			var rasterizer = new SoftwareRasterizer(Width, Height);
			rasterizer.Render(root.Render());
			var (most, all) = (0f, 0f);
			for (var y = 0; y < Height; y++)
			{
				for (var x = 0; x < Width; x++)
				{
					var alpha = rasterizer.ReadLinear(x, y).W;
					(most, all) = (MathF.Max(most, alpha), all + alpha);
				}
			}
			return (most, all);
		}
	}

	[Test]
	public void An_outline_too_thick_for_its_font_says_so_in_the_dump_along_with_the_transformers_name()
	{
		var text = Text("a", new WaveTransformer());
		TextEffects.SetOutlineThickness(text, 1f);
		TextEffects.SetOutlineBrush(text, new SolidColorBrush(Blue));
		Draw(text);
		text.Visual.Dump().ShouldContain(" transformer=WaveTransformer outline=1");
		text.Visual.Dump().ShouldContain("drawn clamped");
	}

	[Test]
	public void Changing_what_it_does_repaints_with_no_layout_shaping_or_allocation()
	{
		var shaper = new ShapedRunCacheTests.CountingShaper();
		var wave = new WaveTransformer();
		var text = WithEffects(Text("your own warmth", wave));
		text.Foreground = Gradient();
		var beside = default(Rect);
		var host = new UIHost();
		var root = host.CreateRoot(UILayer.Default).Root;
		(root.Font, root.Content) = (ShapedRunCacheTests.StandaloneAtlas(shaper), text);
		Frame(0.1f);
		var (content, shapes, measures) = (text.Visual.Content, shaper.Shapes, shaper.Measures);

		var (version, before) = (content!.Version, host.DrawLists[0].Data.Vertices.ToArray());
		wave.Phase = 1f;
		content.Version.ShouldNotBe(version);
		text.MeasureDirty.ShouldBeFalse();
		text.ArrangeDirty.ShouldBeFalse();
		Frame(1f);
		host.DrawLists[0].Data.Vertices.ToArray().ShouldNotBe(before);

		for (var i = 0; i < 16; i++)
			Frame(i);
		Allocations.ShouldAllocateNothing(() =>
		{
			for (var i = 0; i < 64; i++)
				Frame(i);
		});
		beside.Width.ShouldBeGreaterThan(0f);
		text.Visual.Content.ShouldBeSameAs(content);
		(shaper.Shapes, shaper.Measures).ShouldBe((shapes, measures));

		// Nothing changes, so nothing is drawn again
		var revision = host.DrawLists[0].Data.Revision;
		Frame(63);
		host.DrawLists[0].Data.Revision.ShouldBe(revision);

		void Frame(float phase)
		{
			wave.Phase = phase;
			beside = TextEffects.GetCharacterRect(text, 1); // as something put beside a letter asks on every frame
			host.Tick(1.0 / 60.0, 0f, new Vector2(Width, Height));
			host.Render();
		}
	}

	[Test]
	public void One_is_listened_to_only_from_a_live_tree_and_can_be_shared()
	{
		var across = 0f;
		var transformer = new Transformer((in GlyphPlacement _, List<GlyphAppearance> all) => all.Add(new GlyphAppearance { Offset = new Vector2(across, 0f) }));
		var (first, second) = (Text("a", transformer), Text("b", transformer));
		transformer.ListenerCount.ShouldBe(0);

		var panel = new StackPanel();
		var root = Root(panel);
		panel.Children.Add(first);
		panel.Children.Add(second);
		transformer.ListenerCount.ShouldBe(2);
		var still = Lefts();

		across = 0.35f;
		transformer.Change();
		Lefts().ShouldBe([still[0] + across * FontSize, still[1] + across * FontSize], 1e-3f);

		panel.Children.Remove(first);
		transformer.ListenerCount.ShouldBe(1);
		TextEffects.SetTransformer(second, null);
		transformer.ListenerCount.ShouldBe(0);
		Lefts().ShouldBe([still[1]], 1e-3f);

		// What changes while nothing is listening is there when the text comes back
		across = 0.45f;
		transformer.Change();
		var version = first.Visual.Content!.Version;
		panel.Children.Add(first);
		transformer.ListenerCount.ShouldBe(1);
		first.Visual.Content!.Version.ShouldNotBe(version);
		Lefts().ShouldBe([still[1], still[0] + across * FontSize], 1e-3f);

		float[] Lefts() => [.. Draw(root).Chunk(4).Select(static quad => quad[0].Position.X)];
	}

	[Test]
	public void A_view_can_write_one_in_xaml_and_animate_it()
	{
		var view = new TextTransformerView();
		view.InitializeComponent();
		var wave = view.Wave;
		TextEffects.GetTransformer(view.Line).ShouldBeSameAs(wave);
		(wave.Phase, wave.Height).ShouldBe((1f, 0.2f));

		var host = new UIHost();
		host.CreateRoot(UILayer.Default).Root.Content = view.Root;
		Frame();
		var before = host.DrawLists[0].Data.Vertices.ToArray();
		VisualStateManager.GoToState(view.Host, "Along", useTransitions: true).ShouldBeTrue();
		Frame();
		Frame();
		wave.Phase.ShouldBeGreaterThan(1f);
		host.DrawLists[0].Data.Vertices.ToArray().ShouldNotBe(before);

		VisualStateManager.GoToState(view.Host, "Up", useTransitions: true).ShouldBeTrue();
		Frame();
		Frame();
		wave.Height.ShouldBeGreaterThan(0.2f);

		void Frame()
		{
			host.Tick(0.25, 0.25f, new Vector2(Width, Height));
			host.Render();
		}
	}

	/// <summary>Each character's room runs from the end of the one before to the start of the one after, so its glyph lies in
	/// it whatever line it is on and however that is placed.</summary>
	[Test]
	[Arguments(TextAlignment.Left)]
	[Arguments(TextAlignment.Center)]
	[Arguments(TextAlignment.Right)]
	public void A_characters_rect_is_where_it_is_drawn(TextAlignment alignment)
	{
		const string whole = "It's your own warmth. The oil\nonly carries it.";
		var origins = new Dictionary<int, GlyphPlacement>();
		var text = Text(whole, new Transformer((in GlyphPlacement glyph, List<GlyphAppearance> _) => origins[glyph.Index] = glyph));
		(text.TextWrapping, text.TextAlignment, text.Width) = (TextWrapping.Wrap, alignment, 150f);
		Draw(text);

		var height = FontAtlas.Default.LineHeight * FontSize;
		origins.Values.Max(static glyph => glyph.Line).ShouldBeGreaterThan(2);
		foreach (var (index, glyph) in origins)
		{
			var rect = TextEffects.GetCharacterRect(text, index);
			(rect.Y, rect.Height).ShouldBe((glyph.Line * height, height));
			rect.Width.ShouldBe(FontAtlas.Default.MeasureWidth(whole.AsSpan(index, 1)) * FontSize, 1e-2f);
			glyph.Origin.X.ShouldBeInRange(rect.X, rect.Right);
			if (origins.TryGetValue(index + 1, out var next) && next.Line == glyph.Line)
				TextEffects.GetCharacterRect(text, index + 1).X.ShouldBe(rect.Right, 1e-2f);
		}
	}

	// Draws an A and the V after it closer together, as a shaper that kerns does: by what the first of them advances. A
	// joiner takes no room, has no glyph, and is kerned across. Nor has an accent, and a letter with one is closer to
	// what is before it than the letter alone.
	private sealed class KerningShaper : ITextShaper
	{
		public const float Kerning = 0.2f;
		public const char Joiner = '\u200D';
		public const char Accent = '\u0301';

		public float Shape(ReadOnlySpan<char> text, IGlyphSource source, FontFeatureSet features, List<ShapedGlyph> output)
		{
			var pen = 0f;
			for (var i = 0; i < text.Length; i++)
			{
				if (text[i] is Joiner or Accent)
					continue;
				if (i > 0 && i + 1 < text.Length && text[i + 1] == Accent)
					pen -= Kerning;
				if (source.TryGetGlyph(text[i], out var glyph) && glyph.HasGeometry)
					output.Add(new ShapedGlyph(glyph, pen, 0f, 0f, i));
				pen += source.Advance(text[i]);
				if (text[i] == 'A' && text[(i + 1)..].TrimStart(Joiner).StartsWith("V"))
					pen -= Kerning;
			}
			return pen;
		}

		public float Measure(ReadOnlySpan<char> text, IGlyphSource source, FontFeatureSet features) => Shape(text, source, features, []);
	}

	[Test]
	public void A_kerned_characters_rect_starts_where_its_glyph_was_moved_to()
	{
		var root = Root(Text("AVA V"));
		root.Font = ShapedRunCacheTests.StandaloneAtlas(new KerningShaper());
		Draw(root);
		var text = (TextBlock)root.Content!;

		var advance = root.Font.Advance('A') * FontSize;
		var kerned = advance - KerningShaper.Kerning * FontSize;
		float[] starts = [0f, kerned, kerned + advance, kerned + 2f * advance, kerned + 3f * advance, kerned + 4f * advance];
		for (var i = 0; i < starts.Length; i++)
		{
			var rect = TextEffects.GetCharacterRect(text, i);
			rect.X.ShouldBe(starts[i], 1e-3f, $"character {i}");
			rect.Right.ShouldBe(starts[Math.Min(i + 1, starts.Length - 1)], 1e-3f, $"character {i}");
		}
	}

	[Test]
	public void A_character_with_no_glyph_that_is_kerned_across_lies_between_the_two()
	{
		var root = Root(Text($"A{KerningShaper.Joiner}V"));
		root.Font = ShapedRunCacheTests.StandaloneAtlas(new KerningShaper());
		Draw(root);
		var text = (TextBlock)root.Content!;

		var kerned = (root.Font.Advance('A') - KerningShaper.Kerning) * FontSize;
		TextEffects.GetCharacterRect(text, 0).Width.ShouldBe(kerned, 1e-3f);
		var between = TextEffects.GetCharacterRect(text, 1);
		(between.X, between.Width).ShouldBe((TextEffects.GetCharacterRect(text, 2).X, 0f));
		between.X.ShouldBe(kerned, 1e-3f);
	}

	/// <summary>The width of the letter alone is more than that of the letter with its accent, and there is no glyph after them to
	/// tell where they end.</summary>
	[Test]
	[Arguments("")]
	[Arguments(" ")]
	public void An_accent_that_brings_its_letter_closer_ends_where_the_letter_does(string after)
	{
		var root = Root(Text($"bi{KerningShaper.Accent}{after}"));
		root.Font = ShapedRunCacheTests.StandaloneAtlas(new KerningShaper());
		Draw(root);
		var text = (TextBlock)root.Content!;

		var (letter, accent) = (TextEffects.GetCharacterRect(text, 1), TextEffects.GetCharacterRect(text, 2));
		letter.X.ShouldBe((root.Font.Advance('b') - KerningShaper.Kerning) * FontSize, 1e-3f);
		letter.Width.ShouldBe(root.Font.Advance('i') * FontSize, 1e-3f);
		(accent.X, accent.Width).ShouldBe((letter.Right, 0f));
		TextEffects.GetCharacterRect(text, 3).X.ShouldBe(letter.Right, 1e-3f);
	}

	/// <summary>The ellipsis's glyph goes with the last character kept, but isn't where that character lies.</summary>
	[Test]
	public void The_last_character_kept_has_its_own_rect_though_only_the_ellipsis_has_a_glyph()
	{
		var font = FontAtlas.Default;
		font.TryGetGlyph('本', out _).ShouldBeFalse();
		var text = Text("ab日本語日本語");
		(text.TextTrimming, text.Width) = (TextTrimming.CharacterEllipsis, font.MeasureWidth("ab日本…") * FontSize + 1f);
		Draw(text);

		var (before, last) = (TextEffects.GetCharacterRect(text, 2), TextEffects.GetCharacterRect(text, 3));
		before.X.ShouldBe(font.MeasureWidth("ab") * FontSize, 1e-3f);
		before.Right.ShouldBe(last.X, 1e-3f);
		last.X.ShouldBe(font.MeasureWidth("ab日") * FontSize, 1e-3f);
		last.Right.ShouldBe(font.MeasureWidth("ab日本") * FontSize, 1e-3f);
		TextEffects.GetCharacterRect(text, 4).ShouldBe(new Rect(last.Right, 0f, 0f, last.Height));
	}

	[Test]
	public void Either_half_of_a_character_that_takes_two_has_the_rect_of_all_of_it()
	{
		var text = Text("a\U0001F600b");
		Draw(text);
		var whole = TextEffects.GetCharacterRect(text, 1);
		(whole.X, whole.Right).ShouldBe((TextEffects.GetCharacterRect(text, 0).Right, TextEffects.GetCharacterRect(text, 3).X));
		whole.Width.ShouldBeGreaterThan(0f);
		TextEffects.GetCharacterRect(text, 2).ShouldBe(whole);
	}

	[Test]
	public void The_end_of_a_text_and_what_an_ellipsis_stands_for_have_no_width()
	{
		var text = Text("ab\n");
		Draw(text);
		var (font, height) = (FontAtlas.Default, FontAtlas.Default.LineHeight * FontSize);
		TextEffects.GetCharacterRect(text, 2).ShouldBe(new Rect(font.MeasureWidth("ab") * FontSize, 0f, 0f, height));
		TextEffects.GetCharacterRect(text, 3).ShouldBe(new Rect(0f, height, 0f, height));
		TextEffects.GetCharacterRect(Text(""), 0).ShouldBe(new Rect(0f, 0f, 0f, height));
		TextEffects.GetCharacterRect(Text(null!), 0).ShouldBe(new Rect(0f, 0f, 0f, height));

		var cut = Text("warmth carries");
		(cut.TextTrimming, cut.Width) = (TextTrimming.CharacterEllipsis, font.MeasureWidth("warmth…") * FontSize + 1f);
		Draw(cut);
		var end = new Rect(font.MeasureWidth("warmth") * FontSize, 0f, 0f, height);
		TextEffects.GetCharacterRect(cut, 6).ShouldBe(end);
		TextEffects.GetCharacterRect(cut, 14).ShouldBe(end);
	}

	[Test]
	public void A_character_that_is_not_in_the_text_has_no_rect()
	{
		var text = Text("ab");
		Should.Throw<ArgumentOutOfRangeException>(() => TextEffects.GetCharacterRect(text, -1));
		Should.Throw<ArgumentOutOfRangeException>(() => TextEffects.GetCharacterRect(text, 3));
	}
}
