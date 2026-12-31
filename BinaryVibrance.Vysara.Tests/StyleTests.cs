using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Drawing;
using BinaryVibrance.Vysara.Media;
using BinaryVibrance.Vysara.Media.Imaging;
using BinaryVibrance.Vysara.Tests.Sample;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// Style system: <see cref="Style"/> writes the Style rung of the DP precedence ladder (below Local, above
/// Default); <see cref="Style.BasedOn"/> chains base-first so derived setters override base; assigning a new
/// <see cref="Style"/> clears the previous style's setter values before applying the new ones.
/// </summary>
public sealed class StyleTests
{
	[Test]
	public void Style_setter_writes_the_style_rung()
	{
		var tb = new TextBlock();
		var style = new Style
		{
			Setters = { new Setter { Property = TextBlock.FontSizeProperty, Value = 32f } }
		};

		tb.Style = style;

		tb.FontSize.ShouldBe(32f);
	}

	[Test]
	public void Local_value_outranks_style()
	{
		var tb = new TextBlock { FontSize = 20f };
		var style = new Style
		{
			Setters = { new Setter { Property = TextBlock.FontSizeProperty, Value = 32f } }
		};

		tb.Style = style;

		tb.FontSize.ShouldBe(20f); // Local wins
	}

	[Test]
	public void Clearing_style_reverts_to_default()
	{
		var tb = new TextBlock();
		var defaultSize = tb.FontSize;
		var style = new Style
		{
			Setters = { new Setter { Property = TextBlock.FontSizeProperty, Value = 48f } }
		};

		tb.Style = style;
		tb.FontSize.ShouldBe(48f);

		tb.Style = null;
		tb.FontSize.ShouldBe(defaultSize);
	}

	[Test]
	public void Replacing_style_clears_previous_setter_values()
	{
		var tb = new TextBlock();
		var style1 = new Style
		{
			Setters = { new Setter { Property = TextBlock.FontSizeProperty, Value = 24f } }
		};
		var style2 = new Style
		{
			Setters = { new Setter { Property = TextBlock.FontSizeProperty, Value = 36f } }
		};

		tb.Style = style1;
		tb.FontSize.ShouldBe(24f);

		tb.Style = style2;
		tb.FontSize.ShouldBe(36f);
	}

	[Test]
	public void Style_not_lost_when_replaced_with_one_that_omits_the_property()
	{
		var tb = new TextBlock();
		var defaultSize = tb.FontSize;
		var style1 = new Style
		{
			Setters = { new Setter { Property = TextBlock.FontSizeProperty, Value = 24f } }
		};
		var style2 = new Style(); // no FontSize setter

		tb.Style = style1;
		tb.Style = style2;

		tb.FontSize.ShouldBe(defaultSize); // style1's setter was cleared; no new setter → falls to Default
	}

	[Test]
	public void BasedOn_applies_base_style_first_so_derived_setters_override()
	{
		var tb = new TextBlock();
		var baseStyle = new Style
		{
			Setters =
			{
				new Setter { Property = TextBlock.FontSizeProperty, Value = 12f },
			}
		};
		var derived = new Style
		{
			BasedOn = baseStyle,
			Setters = { new Setter { Property = TextBlock.FontSizeProperty, Value = 24f } }
		};

		tb.Style = derived;

		tb.FontSize.ShouldBe(24f); // derived wins over base
	}

	[Test]
	public void BasedOn_properties_not_overridden_by_derived_take_base_value()
	{
		var tb = new TextBlock();
		var baseStyle = new Style
		{
			Setters = { new Setter { Property = TextBlock.FontSizeProperty, Value = 18f } }
		};
		var derived = new Style
		{
			BasedOn = baseStyle,
			Setters = { new Setter { Property = TextBlock.TextProperty, Value = "hello" } }
		};

		tb.Style = derived;

		tb.FontSize.ShouldBe(18f); // from base
		tb.Text.ShouldBe("hello");   // from derived
	}

	/// <summary>A style is checked against its base as it is made, whichever of the two properties is given first.</summary>
	[Test]
	[Arguments(typeof(Border), typeof(TextBlock))]
	[Arguments(typeof(FrameworkElement), typeof(Border))] // a base may be for a base class, not for a derived one
	public void A_style_based_on_one_for_another_type_throws_as_it_is_made_naming_both(Type type, Type baseType)
	{
		var other = new Style { TargetType = baseType };

		Func<Style>[] making =
		[
			() => new Style { TargetType = type, BasedOn = other },
			() => new Style { BasedOn = other, TargetType = type },
		];

		foreach (var make in making)
		{
			var error = Should.Throw<ArgumentException>(() => { make(); });
			error.ParamName.ShouldBe(nameof(Style.BasedOn));
			error.Message.ShouldStartWith($"A style for {type.FullName} can't be based on a style for {baseType.FullName},");
		}
	}

	/// <summary>A style that names no type is for whatever its own base is for, however many such styles there are on the
	/// way to one that names it.</summary>
	[Test]
	public void A_wrong_base_is_found_through_styles_that_name_no_type()
	{
		var untyped = new Style { BasedOn = new Style { BasedOn = new Style { TargetType = typeof(TextBlock) } } };

		Should.Throw<ArgumentException>(() => { _ = new Style { TargetType = typeof(Border), BasedOn = untyped }; })
			.Message.ShouldContain(typeof(TextBlock).FullName!);
		_ = new Style { TargetType = typeof(TextBlock), BasedOn = untyped };
	}

	[Test]
	[Arguments(typeof(Border), typeof(Border))]
	[Arguments(typeof(Border), typeof(FrameworkElement))]
	[Arguments(typeof(Border), null)]
	[Arguments(null, typeof(Border))]
	public void A_style_based_on_one_for_its_type_or_a_base_of_it_or_for_none_applies_both(Type? type, Type? baseType)
	{
		var style = new Style
		{
			TargetType = type,
			BasedOn = new Style { TargetType = baseType, Setters = { new Setter { Property = FrameworkElement.WidthProperty, Value = 10f } } },
			Setters = { new Setter { Property = FrameworkElement.HeightProperty, Value = 20f } },
		};

		var border = new Border { Style = style };

		border.Width.ShouldBe(10f);
		border.Height.ShouldBe(20f);
	}

	// AppStyleView under an application whose resources have `appCard`, which a style in the view's template is based on.
	private static AppStyleView InAnAppWith(Style appCard)
	{
		var app = new Border { Resources = new ResourceDictionary() };
		app.Resources.Add("AppCard", appCard);
		var root = new UIRoot(new DrawListId(0)) { Content = app };
		var view = new AppStyleView();
		view.InitializeComponent();
		app.Child = view;
		root.LayoutPass(new Size(400f, 400f));
		return view;
	}

	/// <summary>The generator can't see the application's resources, so only the run-time check can say what is wrong with a
	/// base from there.</summary>
	[Test]
	public void A_style_in_markup_based_on_one_for_another_type_in_the_applications_resources_throws_naming_both()
	{
		var error = Should.Throw<ArgumentException>(() => InAnAppWith(new Style
		{
			TargetType = typeof(TextBlock),
			Setters = { new Setter { Property = TextBlock.FontSizeProperty, Value = 30f } },
		}));

		error.Message.ShouldContain(typeof(Border).FullName!);
		error.Message.ShouldContain(typeof(TextBlock).FullName!);
	}

	[Test]
	public void A_style_in_markup_takes_the_setters_of_its_base_in_the_applications_resources()
	{
		var view = InAnAppWith(new Style
		{
			TargetType = typeof(FrameworkElement),
			Setters = { new Setter { Property = FrameworkElement.WidthProperty, Value = 10f } },
		});

		var card = (Border)((StackPanel)view.GetTemplateRoot()!).Children[0];
		card.Width.ShouldBe(10f);
		card.Height.ShouldBe(20f);
	}

	/// <summary>Every setter's value is checked before any is applied: a style with one the element refuses (here in its
	/// base, an image brush for text, which can't paint glyphs) throws and leaves the element as it was, its old style still
	/// applied and still its style.</summary>
	[Test]
	public void A_style_with_a_refused_setter_applies_none_of_its_setters()
	{
		var text = new TextBlock();
		var foreground = text.Foreground;
		var old = new Style { Setters = { new Setter { Property = FrameworkElement.WidthProperty, Value = 10f } } };
		text.Style = old;
		var bad = new Style
		{
			BasedOn = new Style
			{
				Setters =
				{
					new Setter { Property = FrameworkElement.HeightProperty, Value = 20f },
					new Setter { Property = TextBlock.ForegroundProperty, Value = new ImageBrush { ImageSource = BitmapSource.FromRgba8(2, 2, new byte[16]) } },
				},
			},
			Setters = { new Setter { Property = FrameworkElement.WidthProperty, Value = 30f } },
		};

		Should.Throw<ArgumentException>(() => text.Style = bad);
		text.Style.ShouldBeSameAs(old);
		text.Width.ShouldBe(10f);
		text.Height.ShouldBe(float.NaN);
		text.Foreground.ShouldBe(foreground);

		Should.Throw<ArgumentException>(() => bad.Apply(text));
		text.Width.ShouldBe(10f);
		text.Height.ShouldBe(float.NaN);

		var wrongType = new Style { Setters = { new Setter { Property = FrameworkElement.WidthProperty, Value = "wide" } } };
		Should.Throw<ArgumentException>(() => text.Style = wrongType);
		text.Width.ShouldBe(10f);
	}

	[Test]
	public void FindResource_walks_up_the_element_tree()
	{
		var root = new Border();
		var child = new TextBlock();
		root.Child = child;

		var dict = new ResourceDictionary();
		dict.Add("MyStyle", new Style
		{
			Setters = { new Setter { Property = TextBlock.FontSizeProperty, Value = 22f } }
		});
		root.Resources = dict;

		var found = child.FindResource("MyStyle");

		found.ShouldNotBeNull();
		found.ShouldBeOfType<Style>();
	}

	[Test]
	public void FindResource_returns_null_when_key_is_absent()
	{
		var tb = new TextBlock();
		tb.FindResource("missing").ShouldBeNull();
	}

	[Test]
	public void ResourceDictionary_MergedDictionaries_searched_in_reverse_order()
	{
		var merged1 = new ResourceDictionary();
		merged1.Add("Key", "first");

		var merged2 = new ResourceDictionary();
		merged2.Add("Key", "second");

		var dict = new ResourceDictionary();
		dict.MergedDictionaries.Add(merged1);
		dict.MergedDictionaries.Add(merged2);

		dict.TryFind("Key", out var value).ShouldBeTrue();
		value.ShouldBe("second"); // merged2 (higher index) wins
	}
}
