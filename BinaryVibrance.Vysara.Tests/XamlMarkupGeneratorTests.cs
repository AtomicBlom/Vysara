using Microsoft.CodeAnalysis;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// Generator coverage for the XML namespaces, generic property elements, ignorable markup, the value converters,
/// <c>{x:Null}</c> / <c>{x:Static}</c>, merged dictionaries and attached properties: the code each form emits, compiled
/// against the Vysara runtime, and the error each malformed form reports at its XAML line.
/// </summary>
public sealed class XamlMarkupGeneratorTests
{
	// Test-only types: members of the extension namespace (BinaryVibrance.Vysara.Extensions), types in the default namespace's other
	// CLR namespaces, and a using: namespace holding static members for {x:Static}.
	private const string CodeBehind = """
		namespace BinaryVibrance.Vysara.Extensions
		{
			public sealed class Glow : BinaryVibrance.Vysara.DependencyObject
			{
				public static readonly BinaryVibrance.Vysara.DependencyProperty<Glow, float> RadiusProperty =
					BinaryVibrance.Vysara.DependencyProperty.RegisterAttached<Glow, float>("Radius", new BinaryVibrance.Vysara.PropertyMetadata<Glow, float>());
				public static void SetRadius(BinaryVibrance.Vysara.UIElement element, float value) => element.SetValue(RadiusProperty, value);
				public static float GetRadius(BinaryVibrance.Vysara.UIElement element) => element.GetValue(RadiusProperty);
			}
			public sealed class Badge : BinaryVibrance.Vysara.Controls.ContentControl
			{
				public BinaryVibrance.Vysara.Point Anchor { get; set; }
				public System.Numerics.Vector2 Scale { get; set; }
				public System.Numerics.Vector3 Offset { get; set; }
				public BinaryVibrance.Vysara.HdrColor? Halo { get; set; }
			}
		}
		namespace BinaryVibrance.Vysara.Shapes { public sealed class Blob : BinaryVibrance.Vysara.Controls.ContentControl { } }
		namespace BinaryVibrance.Vysara.Media { public sealed class Swatch : BinaryVibrance.Vysara.Controls.ContentControl { } }
		namespace BinaryVibrance.Vysara.Documents { public sealed class Page : BinaryVibrance.Vysara.Controls.ContentControl { } }
		namespace Demo
		{
			public partial class V
			{
				public string? Caption { get; set; }
				private void OnRouted(object sender, BinaryVibrance.Vysara.RoutedEvents.RoutedEventArgs e) { }
				private void OnPlain(object sender, System.EventArgs e) { }
				private void OnSelection(object sender, BinaryVibrance.Vysara.Controls.SelectionChangedEventArgs e) { }
				private void OnAny<T>(object sender, T e) { }
				private static void OnStatic(object sender, BinaryVibrance.Vysara.RoutedEvents.RoutedEventArgs e) { }
				private void OnByRef(object sender, ref BinaryVibrance.Vysara.RoutedEvents.RoutedEventArgs e) { }
			}
			public sealed class Caption : BinaryVibrance.Vysara.Controls.ContentControl { }
			public struct Pair { public float A { get; set; } }
			public sealed class Hidden : BinaryVibrance.Vysara.Controls.ContentControl { internal Hidden() { } }
			public sealed class Closed : BinaryVibrance.Vysara.Controls.ContentControl { private Closed() { } }
			public sealed class Gate : BinaryVibrance.Vysara.Controls.ContentControl
			{
				public float Shut { get; private set; }
				public float Built { get; init; }
				public float Inside { get; internal set; }
			}
			public class Level : BinaryVibrance.Vysara.Controls.ContentControl { public float Depth { get; protected set; } }
			// Properties named as Vysara's own templates are, of other types.
			public class Letter : BinaryVibrance.Vysara.DependencyObject
			{
				public string Template { get; set; } = "";
				public string ItemTemplate { get; set; } = "";
				public string ContentTemplate { get; set; } = "";
				public string ItemsPanel { get; set; } = "";
			}
			public class Slot : BinaryVibrance.Vysara.DependencyObject
			{
				public object? Template { get; set; }
				public BinaryVibrance.Vysara.Controls.FrameworkTemplate? ItemTemplate { get; set; }
				public BinaryVibrance.Vysara.Controls.DataTemplate? ContentTemplate { get; set; }
				public object? ItemsPanel { get; set; }
			}
			public class ControlTemplate { }
			public static class Palette
			{
				public const string Title = "Title";
				public static readonly BinaryVibrance.Vysara.Media.Brush Accent = new BinaryVibrance.Vysara.Media.SolidColorBrush(BinaryVibrance.Vysara.HdrColor.FromRgb(1, 2, 3));
				public static readonly BinaryVibrance.Vysara.HdrColor Ink = BinaryVibrance.Vysara.HdrColor.FromRgb(1, 2, 3);
				public static float Gap => 6f;
				public const int Count = 3;
			}
			// Ordinary properties with a helper named as an attached property's setter is, one of which only Tile can call, and
			// attached properties with such a helper written first (Tip) and with no other setter (Kept).
			public sealed class Tile : BinaryVibrance.Vysara.Controls.ContentControl
			{
				public static readonly BinaryVibrance.Vysara.DependencyProperty<Tile, string> HeaderProperty =
					BinaryVibrance.Vysara.DependencyProperty.Register<Tile, string>("Header", new BinaryVibrance.Vysara.PropertyMetadata<Tile, string>());
				public string Header { get => GetValue(HeaderProperty); set => SetValue(HeaderProperty, value); }
				private static void SetHeader(BinaryVibrance.Vysara.Controls.TextBlock part, string text) => part.Text = text;
				public static readonly BinaryVibrance.Vysara.DependencyProperty<Tile, string> FooterProperty =
					BinaryVibrance.Vysara.DependencyProperty.Register<Tile, string>("Footer", new BinaryVibrance.Vysara.PropertyMetadata<Tile, string>());
				public string Footer { get => GetValue(FooterProperty); set => SetValue(FooterProperty, value); }
				internal static void SetFooter(BinaryVibrance.Vysara.Controls.TextBlock part, string text) => part.Text = text;
				public static readonly BinaryVibrance.Vysara.DependencyProperty<Tile, string> TipProperty =
					BinaryVibrance.Vysara.DependencyProperty.RegisterAttached<Tile, string>("Tip", new BinaryVibrance.Vysara.PropertyMetadata<Tile, string>());
				private static void SetTip(BinaryVibrance.Vysara.Controls.TextBlock part, string text) => part.Text = text;
				public static void SetTip(BinaryVibrance.Vysara.UIElement element, string value) => element.SetValue(TipProperty, value);
				public static readonly BinaryVibrance.Vysara.DependencyProperty<Tile, string> KeptProperty =
					BinaryVibrance.Vysara.DependencyProperty.RegisterAttached<Tile, string>("Kept", new BinaryVibrance.Vysara.PropertyMetadata<Tile, string>());
				private static void SetKept(BinaryVibrance.Vysara.UIElement element, string value) => element.SetValue(KeptProperty, value);
			}
		}
		""";

	// A view with `body` inside a StackPanel root that declares every XML namespace the forms use.
	private static string View(string body) => $$"""
		<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
		            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
		            xmlns:vysara="https://github.com/AtomicBlom/Vysara/extensions"
		            xmlns:local="using:Demo"
		            xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
		            xmlns:d="http://schemas.microsoft.com/expression/blend/2008"
		            xmlns:f="urn:foreign"
		            mc:Ignorable="d"
		            x:Class="Demo.V">
		  {{body}}
		</StackPanel>
		""";

	// The XAML line (zero-based) the body's first line lands on in View.
	private const int BodyLine = 9;

	private static int Line(Diagnostic diagnostic) => diagnostic.Location.GetLineSpan().StartLinePosition.Line;

	// Generate `body`, expect no diagnostics, check that the emitted code compiles, and return it.
	private static string Generates(string body)
	{
		var xaml = View(body);
		var result = XamlGeneratorHarness.Run(xaml, CodeBehind);
		result.Diagnostics.ShouldBeEmpty();
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind).ShouldBeEmpty();
		return result.AllGeneratedText();
	}

	// Generate `body` and return its one diagnostic, which must be an error.
	private static Diagnostic Fails(string body)
	{
		var diagnostic = XamlGeneratorHarness.Run(View(body), CodeBehind).Diagnostics.ShouldHaveSingleItem();
		diagnostic.Severity.ShouldBe(DiagnosticSeverity.Error);
		return diagnostic;
	}

	// --- XML namespaces ---

	[Test]
	[Arguments("<Blob />", "new BinaryVibrance.Vysara.Shapes.Blob()")]
	[Arguments("<Swatch />", "new BinaryVibrance.Vysara.Media.Swatch()")]
	[Arguments("<Page />", "new BinaryVibrance.Vysara.Documents.Page()")]
	[Arguments("<Border />", "new BinaryVibrance.Vysara.Controls.Border()")]
	[Arguments("<local:Caption />", "new Demo.Caption()")]
	[Arguments("<vysara:Badge />", "new BinaryVibrance.Vysara.Extensions.Badge()")]
	public void Elements_resolve_in_their_XML_namespace(string body, string expected) =>
		Generates(body).ShouldContain(expected);

	// --- Events ---

	/// <summary>A handler binds to an event as C# binds it to the event's delegate: a routed event's args, an
	/// EventHandler's, and a narrower event's args taken by a handler of their base.</summary>
	[Test]
	[Arguments("<Button Click=\"OnRouted\" />", ".Click += this.OnRouted;")]
	[Arguments("<Slider ValueChanged=\"OnPlain\" />", ".ValueChanged += this.OnPlain;")]
	[Arguments("<ListView SelectionChanged=\"OnSelection\" />", ".SelectionChanged += this.OnSelection;")]
	[Arguments("<ListView SelectionChanged=\"OnRouted\" />", ".SelectionChanged += this.OnRouted;")]
	[Arguments("<Button Click=\"OnAny\" />", ".Click += this.OnAny;")]
	public void Event_handlers_bind_to_the_events_own_delegate(string body, string expected) =>
		Generates(body).ShouldContain(expected);

	[Test]
	[Arguments("<Button Click=\"OnPlain\" />", "'OnPlain(object, RoutedEventArgs)' for event 'Click'")]
	[Arguments("<ListView SelectionChanged=\"OnMissing\" />", "'OnMissing(object, SelectionChangedEventArgs)' for event 'SelectionChanged'")]
	[Arguments("<Button Click=\"OnStatic\" />", "'OnStatic(object, RoutedEventArgs)' for event 'Click'")]
	[Arguments("<Button Click=\"OnByRef\" />", "'OnByRef(object, RoutedEventArgs)' for event 'Click'")]
	public void A_handler_the_event_cannot_bind_to_is_reported(string body, string message)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe("VYSARA010");
		diagnostic.GetMessage().ShouldContain(message);
	}

	[Test]
	[Arguments("<vysara:Nope />", "Nope")]
	[Arguments("<Border vysara:Glow.Bogus=\"1\" />", "Glow.Bogus")]
	[Arguments("<Border vysara:Nope.Radius=\"1\" />", "Nope.Radius")]
	[Arguments("<Border><vysara:Nope.Radius>1</vysara:Nope.Radius></Border>", "Nope.Radius")]
	public void An_unknown_extension_member_is_VYSARA022_at_its_line(string body, string member)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe("VYSARA022");
		diagnostic.GetMessage().ShouldContain($"'{member}'");
		Line(diagnostic).ShouldBe(BodyLine);
	}

	[Test]
	public void The_stroke_extensions_set_on_a_shape()
	{
		var code = Generates("""<Path Data="M 0,0 L 10,0" Stroke="Red" vysara:StrokeTrim.End="0.5" vysara:StrokeBrushMapping.Mode="AlongLength" />""");
		code.ShouldContain("global::BinaryVibrance.Vysara.Extensions.StrokeTrim.SetEnd(");
		code.ShouldContain("global::BinaryVibrance.Vysara.Extensions.StrokeBrushMappingMode.AlongLength");
	}

	[Test]
	public void Typography_NumeralAlignment_is_WinUI_s_attached_property_on_a_text_block()
	{
		var code = Generates("""<TextBlock Text="12" Typography.NumeralAlignment="Tabular" />""");
		code.ShouldContain("global::BinaryVibrance.Vysara.Documents.Typography.SetNumeralAlignment(");
		code.ShouldContain("global::BinaryVibrance.Vysara.FontNumeralAlignment.Tabular");
		Generates("""<TextBlock Text="12"><Typography.NumeralAlignment>Proportional</Typography.NumeralAlignment></TextBlock>""")
			.ShouldContain("global::BinaryVibrance.Vysara.FontNumeralAlignment.Proportional");
	}

	[Test]
	[Arguments("<Border Typography.NumeralAlignment=\"Tabular\" />", "VYSARA004")]
	[Arguments("<TextBlock Typography.NumeralAlignment=\"Wide\" />", "VYSARA012")]
	public void Typography_NumeralAlignment_off_a_text_block_or_with_an_unknown_value_is_reported_at_its_line(string body, string id)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe(id);
		Line(diagnostic).ShouldBe(BodyLine);
	}

	[Test]
	[Arguments("<Border vysara:StrokeTrim.End=\"0.5\" />")]
	[Arguments("<Border><vysara:StrokeTrim.End>0.5</vysara:StrokeTrim.End></Border>")]
	public void An_attached_property_on_an_element_its_setter_does_not_take_is_VYSARA004_at_its_line(string body)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe("VYSARA004");
		diagnostic.GetMessage().ShouldContain("'StrokeTrim.End'");
		Line(diagnostic).ShouldBe(BodyLine);
	}

	[Test]
	[Arguments("x:Key=\"S\" TargetType=\"Border\"", "'BinaryVibrance.Vysara.Controls.Border'")]
	[Arguments("TargetType=\"Border\"", "'BinaryVibrance.Vysara.Controls.Border'")]
	[Arguments("x:Key=\"S\" TargetType=\"FrameworkElement\"", "'BinaryVibrance.Vysara.FrameworkElement'")] // a TextBlock is one, but not every one is
	public void An_attached_property_set_by_a_style_whose_TargetType_its_setter_does_not_take_is_VYSARA004_at_its_line(string style, string target)
	{
		var diagnostic = Fails($"""
			<StackPanel.Resources>
			  <Style {style}>
			    <Setter Value="1"
			            Property="vysara:TextEffects.OutlineThickness" />
			  </Style>
			</StackPanel.Resources>
			""");
		diagnostic.Id.ShouldBe("VYSARA004");
		diagnostic.GetMessage().ShouldBe($"{target} has no settable property 'vysara:TextEffects.OutlineThickness'");
		Line(diagnostic).ShouldBe(BodyLine + 3);
	}

	/// <summary>A view needn't name its base in its code-behind, the only half of it the generator sees. This view's is its
	/// root's type; another view's can't be told, so what a style for it sets is let through. A class that derives from a view
	/// has what the view has.</summary>
	[Test]
	[Arguments("local:V", "Canvas.Left", null)]
	[Arguments("local:Card", "Canvas.Left", null)]
	[Arguments("local:V", "vysara:TextEffects.OutlineThickness", "VYSARA004")] // a ContentControl, so no TextBlock
	[Arguments("local:V", "FrameworkElement.Width", null)]
	[Arguments("local:V", "Control.Padding", null)]
	[Arguments("local:Card", "FrameworkElement.Width", null)]
	[Arguments("local:Card", "Control.Padding", null)]
	[Arguments("local:V", "TextBlock.FontSize", "VYSARA018")]
	[Arguments("local:Card", "TextBlock.FontSize", "VYSARA018")] // sealed, so no view is one
	[Arguments("local:V", "Width", null)]
	[Arguments("local:V", "RadiusX", "VYSARA018")]
	[Arguments("local:BigCard", "Canvas.Left", null)]
	[Arguments("local:BigCard", "FrameworkElement.Width", null)]
	[Arguments("local:BigCard", "TextBlock.FontSize", "VYSARA018")]
	[Arguments("local:BigV", "Control.Padding", null)]
	[Arguments("local:BigV", "vysara:TextEffects.OutlineThickness", "VYSARA004")]
	public void A_style_for_a_view_whose_code_behind_names_no_base_sets_what_the_view_may_take(string type, string property, string? id)
	{
		const string codeBehind = "namespace Demo { public partial class V { } public partial class Card { } public class BigV : V { } public class BigCard : Card { } }";
		var xaml = $"""
			<ContentControl xmlns="https://github.com/AtomicBlom/Vysara/ui"
			                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			                xmlns:vysara="https://github.com/AtomicBlom/Vysara/extensions"
			                xmlns:local="using:Demo"
			                x:Class="Demo.V">
			  <ContentControl.Resources>
			    <Style TargetType="{type}"><Setter Property="{property}" Value="1" /></Style>
			  </ContentControl.Resources>
			</ContentControl>
			""";
		XamlGeneratorHarness.Run(xaml, codeBehind).DiagnosticIds().ShouldBe(id is null ? [] : [id]);
		XamlGeneratorHarness.CompileErrors(xaml, codeBehind).ShouldBeEmpty();
	}

	/// <summary>Such a view can be a template's root, and is an element there, so it may have visual states.</summary>
	[Test]
	public void Visual_states_on_a_view_whose_code_behind_names_no_base()
	{
		var xaml = View(string.Format(InDataTemplate,
			"<local:Card><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\" /></VisualStateManager.VisualStateGroups></local:Card>"));
		XamlGeneratorHarness.Run(xaml, "namespace Demo { public partial class V { } public partial class Card { } }").Diagnostics.ShouldBeEmpty();
	}

	/// <summary>Such a view has resources, named through its own type or a base it may have. That is no sealed type, so it is
	/// never a <c>Grid</c>.</summary>
	[Test]
	[Arguments("<local:Card.Resources><Style TargetType=\"Border\" /></local:Card.Resources>", null)]
	[Arguments("<FrameworkElement.Resources><Style TargetType=\"Border\" /></FrameworkElement.Resources>", null)]
	[Arguments("<ContentControl.Resources><Style TargetType=\"Border\" /></ContentControl.Resources>", null)]
	[Arguments("<Grid.Resources />", "VYSARA004")]
	[Arguments("<Grid.ColumnDefinitions><ColumnDefinition /></Grid.ColumnDefinitions>", "VYSARA004")]
	[Arguments("<Nope.Resources />", "VYSARA003")]
	[Arguments("<SolidColorBrush.Resources />", "VYSARA004")]
	public void A_property_element_of_a_view_whose_code_behind_names_no_base(string propertyElement, string? id)
	{
		const string codeBehind = "namespace Demo { public partial class V { } public partial class Card { } }";
		var xaml = View(string.Format(InDataTemplate, $"<local:Card>{propertyElement}</local:Card>"));
		XamlGeneratorHarness.Run(xaml, codeBehind).DiagnosticIds().ShouldBe(id is null ? [] : [id]);
		XamlGeneratorHarness.CompileErrors(xaml, codeBehind, unseen: "namespace Demo { partial class Card : BinaryVibrance.Vysara.Controls.ContentControl { } }")
			.ShouldBeEmpty();
	}

	/// <summary>A class that derives from such a view has its resources too, named through itself, the view, or a base the view
	/// may have.</summary>
	[Test]
	[Arguments("local:BigCard")]
	[Arguments("local:Card")]
	[Arguments("FrameworkElement")]
	public void The_resources_of_a_class_that_derives_from_a_view_whose_code_behind_names_no_base(string owner)
	{
		var xaml = View(string.Format(InDataTemplate, $"<local:BigCard><{owner}.Resources><Style TargetType=\"Border\" /></{owner}.Resources></local:BigCard>"));
		const string codeBehind = "namespace Demo { public partial class V { } public partial class Card { } public class BigCard : Card { } }";
		XamlGeneratorHarness.Run(xaml, codeBehind).Diagnostics.ShouldBeEmpty();
		XamlGeneratorHarness.CompileErrors(xaml, codeBehind, unseen: "namespace Demo { partial class Card : BinaryVibrance.Vysara.Controls.ContentControl { } }")
			.ShouldBeEmpty();
	}

	// Views whose code-behind names no base (Card, Blank, Own), and does (Named), a class that derives from the first, one that
	// isn't partial and one that is static, so that they are no view's, and what holds the derived class, or an interface.
	private const string Views = """
		namespace Demo
		{
			public partial class V { }
			public partial class Card { }
			public class BigCard : Card { public string Extra { get; set; } = ""; }
			public partial class Blank { public string Title { get; set; } = ""; }
			public partial class Own { public string Title { get; } = ""; }
			public partial class Named : BinaryVibrance.Vysara.Controls.ContentControl { public string Title { get; set; } = ""; }
			public class Plain { }
			public static partial class Tools { }
			public interface ITile { }
			[BinaryVibrance.Vysara.ContentProperty(Name = "Items")]
			public class Deck : BinaryVibrance.Vysara.DependencyObject { public System.Collections.Generic.List<BigCard> Items { get; } = new(); }
			[BinaryVibrance.Vysara.ContentProperty(Name = "Items")]
			public class Wall : BinaryVibrance.Vysara.DependencyObject { public System.Collections.Generic.List<ITile> Items { get; } = new(); }
		}
		""";

	private static string NameTheBase(string view) =>
		$"; if {view} is a view, name its root's type as its base class in its code-behind, which is all that another view sees of it (partial class {view} : ContentControl); a root of a sealed type, such as a Grid, has to go in a ContentControl first";

	/// <summary>Such a view is no element that another view can hold, and has none of its base's properties, as far as the
	/// generator can see: the error says to name the base.</summary>
	[Test]
	[Arguments("<local:Card />", "VYSARA026", "'StackPanel' cannot hold a Card: its Children takes a UIElement")]
	[Arguments("<StackPanel.Children><local:Card Width=\"10\" /></StackPanel.Children>", "VYSARA026", "'StackPanel' cannot hold a Card: its Children takes a UIElement")]
	[Arguments("<local:BigCard />", "VYSARA026", "'StackPanel' cannot hold a BigCard: its Children takes a UIElement")]
	[Arguments("<StackPanel.Resources><local:Wall x:Key=\"W\"><local:Card /></local:Wall></StackPanel.Resources>", "VYSARA026", "'Wall' cannot hold a Card: its Items takes a ITile")]
	[Arguments("<local:Card Width=\"10\" />", "VYSARA004", "'Demo.Card' has no settable property 'Width'")]
	[Arguments("<local:BigCard Width=\"10\" />", "VYSARA004", "'Demo.BigCard' has no settable property 'Width'")]
	[Arguments("<local:Card Grid.Row=\"1\" />", "VYSARA004", "'Demo.Card' has no settable property 'Grid.Row'")]
	[Arguments("<local:Card><local:Card.Width>10</local:Card.Width></local:Card>", "VYSARA004", "'Demo.Card' has no settable property 'Width'")]
	[Arguments("<local:Card><FrameworkElement.Width>10</FrameworkElement.Width></local:Card>", "VYSARA004", "'Demo.Card' has no settable property 'FrameworkElement.Width'")]
	[Arguments("<local:Card><local:Named.Title>a</local:Named.Title></local:Card>", "VYSARA004", "'Demo.Card' has no settable property 'Named.Title'")]
	[Arguments("<local:Card><local:Blank.Title>a</local:Blank.Title></local:Card>", "VYSARA004", "'Demo.Card' has no settable property 'Blank.Title'")]
	[Arguments("<local:Card><Grid.Row>1</Grid.Row></local:Card>", "VYSARA004", "'Demo.Card' has no settable property 'Grid.Row'")]
	public void An_error_that_a_views_unnamed_base_may_be_the_reason_for_says_to_name_it(string body, string id, string message)
	{
		var xaml = View(id == "VYSARA026" ? body : string.Format(InDataTemplate, body));
		var diagnostic = XamlGeneratorHarness.Run(xaml, Views).Diagnostics.ShouldHaveSingleItem();
		diagnostic.Id.ShouldBe(id);
		diagnostic.GetMessage().ShouldBe(message + NameTheBase("Card"));
		Line(diagnostic).ShouldBe(BodyLine);
	}

	/// <summary>It doesn't where naming one would not help: the class is no view's, has a base that is seen, or has the property
	/// itself with no setter; what is asked of it is to be of a type that no view is, being sealed, no element or derived from
	/// the view; or the property is asked of another object.</summary>
	[Test]
	[Arguments("<local:Plain />", "VYSARA026", "'StackPanel' cannot hold a Plain: its Children takes a UIElement")]
	[Arguments("<local:Tools />", "VYSARA026", "'StackPanel' cannot hold a Tools: its Children takes a UIElement")]
	[Arguments("<StackPanel.Resources><local:Deck x:Key=\"D\"><local:Card /></local:Deck></StackPanel.Resources>", "VYSARA026", "'Deck' cannot hold a Card: its Items takes a BigCard")]
	[Arguments("<Border><Border.RenderTransform><TransformGroup><local:Card /></TransformGroup></Border.RenderTransform></Border>", "VYSARA026", "'TransformGroup' cannot hold a Card: its Children takes a Transform")]
	[Arguments("<local:Named Nope=\"10\" />", "VYSARA004", "'Demo.Named' has no settable property 'Nope'")]
	[Arguments("<local:Own Title=\"a\" />", "VYSARA004", "'Demo.Own' has no settable property 'Title'")]
	[Arguments("<local:Card><Grid.Resources /></local:Card>", "VYSARA004", "'Demo.Card' has no settable property 'Grid.Resources'")]
	[Arguments("<local:Card><Brush.Opacity>1</Brush.Opacity></local:Card>", "VYSARA004", "'Demo.Card' has no settable property 'Brush.Opacity'")]
	[Arguments("<local:Card><local:BigCard.Extra>a</local:BigCard.Extra></local:Card>", "VYSARA004", "'Demo.Card' has no settable property 'BigCard.Extra'")]
	[Arguments("<Border><local:Card.Width>10</local:Card.Width></Border>", "VYSARA004", "'Demo.Card' has no settable property 'Width'")]
	public void An_error_that_a_views_base_is_not_the_reason_for_says_nothing_of_it(string body, string id, string message)
	{
		var diagnostic = XamlGeneratorHarness.Run(View(id == "VYSARA026" ? body : string.Format(InDataTemplate, body)), Views).Diagnostics.ShouldHaveSingleItem();
		diagnostic.Id.ShouldBe(id);
		diagnostic.GetMessage().ShouldBe(message);
	}

	/// <summary>With its base named, a view is held and has its properties set.</summary>
	[Test]
	public void A_view_whose_code_behind_names_its_base_is_used_as_an_element()
	{
		var xaml = View("<local:Named Width=\"10\" Grid.Row=\"1\" />");
		XamlGeneratorHarness.Run(xaml, Views).Diagnostics.ShouldBeEmpty();
		XamlGeneratorHarness.CompileErrors(xaml, Views).ShouldBeEmpty();
	}

	/// <summary>A static helper that takes something else, named as an attached property's setter is, is not taken for the
	/// setter of an ordinary property, nor for an attached one's where only its owner can call it.</summary>
	[Test]
	[Arguments("<StackPanel.Resources><Style TargetType=\"local:Tile\"><Setter Property=\"Header\" Value=\"a\" /></Style></StackPanel.Resources>")]
	[Arguments("<StackPanel.Resources><Style TargetType=\"local:Tile\"><Setter Property=\"local:Tile.Header\" Value=\"a\" /></Style></StackPanel.Resources>")]
	[Arguments("<StackPanel.Resources><Style TargetType=\"local:Tile\"><Setter Property=\"Footer\" Value=\"a\" /></Style></StackPanel.Resources>")]
	[Arguments("<StackPanel.Resources><Style TargetType=\"Border\"><Setter Property=\"local:Tile.Tip\" Value=\"a\" /></Style></StackPanel.Resources>")]
	[Arguments("<Border local:Tile.Tip=\"a\" />")]
	[Arguments("<local:Tile x:Name=\"T\"><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualState x:Name=\"S\"><VisualState.Setters><Setter Target=\"T.Header\" Value=\"a\" /><Setter Target=\"T.(local:Tile.Tip)\" Value=\"a\" /></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></local:Tile>")]
	public void A_helper_named_as_a_setter_is_does_not_stand_in_for_one(string body) =>
		Generates(body);

	[Test]
	public void Visual_states_on_an_object_that_is_no_element_are_VYSARA004_at_their_line()
	{
		var diagnostic = Fails("""
			<Border>
			  <Border.Background>
			    <SolidColorBrush>
			      <VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G" /></VisualStateManager.VisualStateGroups>
			    </SolidColorBrush>
			  </Border.Background>
			</Border>
			""");
		diagnostic.Id.ShouldBe("VYSARA004");
		Line(diagnostic).ShouldBe(BodyLine + 3);
	}

	private const string InControlTemplate = "<ContentControl><ContentControl.Template><ControlTemplate>{0}</ControlTemplate></ContentControl.Template></ContentControl>";
	private const string InDataTemplate = "<ContentPresenter><ContentPresenter.ContentTemplate><DataTemplate>{0}</DataTemplate></ContentPresenter.ContentTemplate></ContentPresenter>";
	private const string InStyle = "<StackPanel.Resources><Style TargetType=\"TextBlock\">{0}</Style></StackPanel.Resources>";

	/// <summary>An object a property's type can't hold is reported at the line of the element that gives it: an ordinary
	/// property's, an attached one's, wherever it is written, and a style's <c>&lt;Setter.Value&gt;</c>.</summary>
	[Test]
	[Arguments("{0}", "<Border>\n<Border.Background><Border /></Border.Background>\n</Border>", "Border.Background (takes one Brush)")]
	[Arguments("{0}", "<TextBlock>\n<vysara:TextEffects.OutlineBrush><Border /></vysara:TextEffects.OutlineBrush>\n</TextBlock>", "TextEffects.OutlineBrush (takes one Brush)")]
	[Arguments("{0}", "<TextBlock>\n<vysara:TextEffects.OutlineThickness><Border /></vysara:TextEffects.OutlineThickness>\n</TextBlock>", "TextEffects.OutlineThickness (takes one Single)")]
	[Arguments(InControlTemplate, "<TextBlock>\n<vysara:TextEffects.OutlineBrush><Border /></vysara:TextEffects.OutlineBrush>\n</TextBlock>", "TextEffects.OutlineBrush (takes one Brush)")]
	[Arguments(InDataTemplate, "<TextBlock>\n<vysara:TextEffects.OutlineBrush><Border /></vysara:TextEffects.OutlineBrush>\n</TextBlock>", "TextEffects.OutlineBrush (takes one Brush)")]
	[Arguments(InStyle, "<Setter Property=\"vysara:TextEffects.OutlineBrush\">\n<Setter.Value><Border /></Setter.Value>\n</Setter>", "Setter.Value (takes one value of vysara:TextEffects.OutlineBrush's type, BinaryVibrance.Vysara.Media.Brush?)")]
	[Arguments(InStyle, "<Setter Property=\"Foreground\">\n<Setter.Value><Border /></Setter.Value>\n</Setter>", "Setter.Value (takes one value of Foreground's type, BinaryVibrance.Vysara.Media.Brush?)")]
	public void An_object_the_property_cannot_hold_is_VYSARA020_at_its_line(string around, string body, string property)
	{
		var diagnostic = Fails(around.Replace("{0}", body));
		diagnostic.Id.ShouldBe("VYSARA020");
		diagnostic.GetMessage().ShouldContain($"'{property}'");
		Line(diagnostic).ShouldBe(BodyLine + 1);
	}

	/// <summary>An element that names no type is reported as that, not as the wrong type for the property.</summary>
	[Test]
	[Arguments("<TextBlock><vysara:TextEffects.OutlineBrush><Nope /></vysara:TextEffects.OutlineBrush></TextBlock>")]
	[Arguments("<StackPanel.Resources><Style TargetType=\"TextBlock\"><Setter Property=\"vysara:TextEffects.OutlineBrush\"><Setter.Value><Nope /></Setter.Value></Setter></Style></StackPanel.Resources>")]
	public void An_object_of_no_known_type_for_an_attached_property_is_VYSARA003(string body) =>
		Fails(body).Id.ShouldBe("VYSARA003");

	/// <summary>A style sets only what its TargetType has, whether the property is named alone or through the type that has
	/// it.</summary>
	[Test]
	[Arguments("Border", "TextBlock.FontSize", "'BinaryVibrance.Vysara.Controls.Border'")]
	[Arguments("Border", "FontSize", "'BinaryVibrance.Vysara.Controls.Border'")]
	[Arguments("Border", "local:Tile.Kept", "'BinaryVibrance.Vysara.Controls.Border'")] // attached, but its setter is private
	[Arguments("FrameworkElement", "Control.Background", "'BinaryVibrance.Vysara.FrameworkElement'")] // a Button is one, but not every one has it
	public void A_property_set_by_a_style_whose_TargetType_does_not_have_it_is_VYSARA018_at_its_line(string target, string property, string on)
	{
		var diagnostic = Fails($"""
			<StackPanel.Resources>
			  <Style x:Key="S" TargetType="{target}">
			    <Setter Value="1"
			            Property="{property}" />
			  </Style>
			</StackPanel.Resources>
			""");
		diagnostic.Id.ShouldBe("VYSARA018");
		diagnostic.GetMessage().ShouldBe($"Setter Property '{property}' does not resolve to a dependency property '{property}Property' on {on}");
		Line(diagnostic).ShouldBe(BodyLine + 3);
	}

	/// <summary>A property element for a property its object doesn't have, one with a grammar of its own included, names the
	/// object and not the type that has the property; one named through a type that doesn't have it either, a base of the
	/// object's own included, names that type.</summary>
	[Test]
	[Arguments("<StackPanel>\n<Grid.ColumnDefinitions><ColumnDefinition /></Grid.ColumnDefinitions>\n</StackPanel>", "'BinaryVibrance.Vysara.Controls.StackPanel' has no settable property 'Grid.ColumnDefinitions'")]
	[Arguments("<StackPanel>\n<Grid.RowDefinitions><RowDefinition /></Grid.RowDefinitions>\n</StackPanel>", "'BinaryVibrance.Vysara.Controls.StackPanel' has no settable property 'Grid.RowDefinitions'")]
	[Arguments("<Border><Border.Background><SolidColorBrush>\n<SolidColorBrush.Resources><Style x:Key=\"S\" TargetType=\"Border\" /></SolidColorBrush.Resources>\n</SolidColorBrush></Border.Background></Border>", "'BinaryVibrance.Vysara.Media.SolidColorBrush' has no settable property 'Resources'")]
	[Arguments("<Border><Border.Background><SolidColorBrush>\n<Border.Resources />\n</SolidColorBrush></Border.Background></Border>", "'BinaryVibrance.Vysara.Media.SolidColorBrush' has no settable property 'Border.Resources'")]
	[Arguments("<Border>\n<Button.Background>Red</Button.Background>\n</Border>", "'BinaryVibrance.Vysara.Controls.Border' has no settable property 'Button.Background'")]
	[Arguments("<Border>\n<Grid.Resources />\n</Border>", "'BinaryVibrance.Vysara.Controls.Border' has no settable property 'Grid.Resources'")]
	[Arguments("<Button>\n<Slider.Template><ControlTemplate><Border /></ControlTemplate></Slider.Template>\n</Button>", "'BinaryVibrance.Vysara.Controls.Button' has no settable property 'Slider.Template'")]
	[Arguments("<ItemsControl>\n<ListView.ItemTemplate><DataTemplate><TextBlock /></DataTemplate></ListView.ItemTemplate>\n</ItemsControl>", "'BinaryVibrance.Vysara.Controls.ItemsControl' has no settable property 'ListView.ItemTemplate'")]
	[Arguments("<ItemsControl>\n<ListView.ItemsPanel><ItemsPanelTemplate><StackPanel /></ItemsPanelTemplate></ListView.ItemsPanel>\n</ItemsControl>", "'BinaryVibrance.Vysara.Controls.ItemsControl' has no settable property 'ListView.ItemsPanel'")]
	[Arguments("<ContentPresenter>\n<ContentControl.ContentTemplate><DataTemplate><TextBlock /></DataTemplate></ContentControl.ContentTemplate>\n</ContentPresenter>", "'BinaryVibrance.Vysara.Controls.ContentControl' has no settable property 'ContentTemplate'")]
	[Arguments("<Border>\n<UIElement.Background>Red</UIElement.Background>\n</Border>", "'BinaryVibrance.Vysara.UIElement' has no settable property 'Background'")]
	[Arguments("<Button>\n<UIElement.Template><ControlTemplate><Border /></ControlTemplate></UIElement.Template>\n</Button>", "'BinaryVibrance.Vysara.UIElement' has no settable property 'Template'")]
	[Arguments("<Border>\n<vysara:GridSplitter.MinimumTrackSize>1</vysara:GridSplitter.MinimumTrackSize>\n</Border>", "'BinaryVibrance.Vysara.Controls.Border' has no settable property 'GridSplitter.MinimumTrackSize'")]
	public void A_property_element_its_object_does_not_have_is_VYSARA004_at_its_line(string body, string message)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe("VYSARA004");
		diagnostic.GetMessage().ShouldBe(message);
		Line(diagnostic).ShouldBe(BodyLine + 1);
	}

	[Test]
	public void The_text_effects_set_on_a_text_block()
	{
		var code = Generates("""<TextBlock Text="Go" vysara:TextEffects.OutlineThickness="0.08" vysara:TextEffects.OutlineBrush="Black" vysara:TextEffects.ShadowOffset="0.05,0.1" vysara:TextEffects.ShadowSoftness="0.2" vysara:TextEffects.ShadowBrush="#80000000" />""");
		code.ShouldContain("global::BinaryVibrance.Vysara.Extensions.TextEffects.SetOutlineThickness(");
		code.ShouldContain("global::BinaryVibrance.Vysara.Extensions.TextEffects.SetOutlineBrush(");
		code.ShouldContain("global::BinaryVibrance.Vysara.Extensions.TextEffects.SetShadowOffset(");
		code.ShouldContain("global::BinaryVibrance.Vysara.Extensions.TextEffects.SetShadowSoftness(");
		code.ShouldContain("global::BinaryVibrance.Vysara.Extensions.TextEffects.SetShadowBrush(");
	}

	[Test]
	[Arguments("<Border vysara:TextEffects.OutlineThickness=\"0.1\" />", "VYSARA004")]
	[Arguments("<TextBox vysara:TextEffects.ShadowBrush=\"Black\" />", "VYSARA004")]
	[Arguments("<TextBlock vysara:TextEffects.ShadowOffset=\"near\" />", "VYSARA012")]
	public void A_text_effect_off_a_text_block_or_with_a_value_that_does_not_convert_is_reported_at_its_line(string body, string id)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe(id);
		Line(diagnostic).ShouldBe(BodyLine);
	}

	[Test]
	public void An_element_in_a_foreign_namespace_is_unknown_and_a_foreign_attribute_is_ignored_with_a_warning()
	{
		Fails("<f:Widget />").Id.ShouldBe("VYSARA003");

		var warning = XamlGeneratorHarness.Run(View("<Border f:Tag=\"x\" />"), CodeBehind).Diagnostics.ShouldHaveSingleItem();
		warning.Id.ShouldBe("VYSARA013");
		warning.Severity.ShouldBe(DiagnosticSeverity.Warning);
	}

	// --- Ignorable (design-time) markup ---

	[Test]
	public void Ignorable_markup_is_skipped()
	{
		var code = Generates("""
			<d:DesignNote Text="designer only" />
			<Border d:Background="Red" Width="10">
			  <d:Border.Padding>4</d:Border.Padding>
			  <Border.Child>
			    <TextBlock d:Text="design" Text="real" />
			  </Border.Child>
			</Border>
			""");
		code.ShouldNotContain("DesignNote");
		code.ShouldNotContain("design\"");
		code.ShouldNotContain("Padding");
		code.ShouldContain(".Text = \"real\";");
	}

	// --- Property elements ---

	[Test]
	[Arguments("<Border><Border.Padding>1,2</Border.Padding></Border>", ".Padding = new global::BinaryVibrance.Vysara.Thickness(1f, 2f);")]
	[Arguments("<Border><FrameworkElement.Margin>3</FrameworkElement.Margin></Border>", ".Margin = new global::BinaryVibrance.Vysara.Thickness(3f);")]
	[Arguments("<Border><Border.Background>Gold</Border.Background></Border>", ".Background = new global::BinaryVibrance.Vysara.Media.SolidColorBrush(global::BinaryVibrance.Vysara.HdrColor.FromRgb(255, 215, 0));")]
	[Arguments("<Border><Border.Child><TextBlock x:Name=\"Inner\" /></Border.Child></Border>", ".Child = Inner;")]
	[Arguments("<StackPanel x:Name=\"P\"><StackPanel.Children><TextBlock x:Name=\"A\" /><TextBlock x:Name=\"B\" /></StackPanel.Children></StackPanel>", "P.Children.Add(B);")]
	[Arguments("<vysara:Badge><vysara:Badge.Content><TextBlock x:Name=\"C\" /></vysara:Badge.Content></vysara:Badge>", ".Content = C;")]
	[Arguments("<Canvas><Border x:Name=\"Pin\"><Canvas.Left>5</Canvas.Left></Border></Canvas>", "global::BinaryVibrance.Vysara.Controls.Canvas.SetLeft(Pin, 5f);")]
	[Arguments("<Border x:Name=\"G\"><vysara:Glow.Radius>2</vysara:Glow.Radius></Border>", "global::BinaryVibrance.Vysara.Extensions.Glow.SetRadius(G, 2f);")]
	public void Property_elements_set_any_property(string body, string expected) =>
		Generates(body).ShouldContain(expected);

	[Test]
	[Arguments("<Border><Border.Bogus>1</Border.Bogus></Border>", "VYSARA004")]
	[Arguments("<Border><Nope.Prop>1</Nope.Prop></Border>", "VYSARA003")]
	[Arguments("<Border><Nope.Resources /></Border>", "VYSARA003")]
	[Arguments("<Button><Nope.Template><ControlTemplate><Border /></ControlTemplate></Nope.Template></Button>", "VYSARA003")]
	[Arguments("<Border><Canvas.Bogus>1</Canvas.Bogus></Border>", "VYSARA004")]
	[Arguments("<Border><Border.Padding /></Border>", "VYSARA020")]
	[Arguments("<Border><Border.Child>text<TextBlock /></Border.Child></Border>", "VYSARA020")]
	[Arguments("<Border><Border.Child><TextBlock /><TextBlock /></Border.Child></Border>", "VYSARA020")]
	[Arguments("<Border><Border.Padding>1,2,3</Border.Padding></Border>", "VYSARA012")]
	public void A_bad_property_element_is_an_error_at_its_line(string body, string id)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe(id);
		Line(diagnostic).ShouldBe(BodyLine);
	}

	/// <summary>The error is at the object, not at the property element, and names what the collection takes.</summary>
	[Test]
	public void An_object_a_collections_property_element_cant_take_is_VYSARA026_at_its_line()
	{
		var diagnostic = Fails("""
			<StackPanel.Children>
			  <TextBlock />
			  <SolidColorBrush />
			</StackPanel.Children>
			""");
		diagnostic.Id.ShouldBe("VYSARA026");
		Line(diagnostic).ShouldBe(BodyLine + 2);
		diagnostic.GetMessage().ShouldBe("'StackPanel' cannot hold a SolidColorBrush: its Children takes a UIElement");
	}

	// --- Value converters ---

	[Test]
	[Arguments("<vysara:Badge Anchor=\"10,20\" />", ".Anchor = new global::BinaryVibrance.Vysara.Point(10f, 20f);")]
	[Arguments("<vysara:Badge Anchor=\" 1.5  -2 \" />", ".Anchor = new global::BinaryVibrance.Vysara.Point(1.5f, -2f);")]
	[Arguments("<vysara:Badge Scale=\"2 3\" />", ".Scale = new global::System.Numerics.Vector2(2f, 3f);")]
	[Arguments("<vysara:Badge Offset=\"1,2,3\" />", ".Offset = new global::System.Numerics.Vector3(1f, 2f, 3f);")]
	[Arguments("<Border Background=\"cornflowerblue\" />", ".Background = new global::BinaryVibrance.Vysara.Media.SolidColorBrush(global::BinaryVibrance.Vysara.HdrColor.FromRgb(100, 149, 237));")]
	[Arguments("<Border Background=\"Transparent\" />", ".Background = new global::BinaryVibrance.Vysara.Media.SolidColorBrush(global::BinaryVibrance.Vysara.HdrColor.FromRgb(255, 255, 255, 0));")]
	[Arguments("<Border Background=\"#80FF0000\" />", ".Background = new global::BinaryVibrance.Vysara.Media.SolidColorBrush(global::BinaryVibrance.Vysara.HdrColor.FromRgb(255, 0, 0, 128));")]
	[Arguments("<Border Padding=\"1,2,3,4\" />", ".Padding = new global::BinaryVibrance.Vysara.Thickness(1f, 2f, 3f, 4f);")]
	[Arguments("<Border CornerRadius=\"4\" />", ".CornerRadius = new global::BinaryVibrance.Vysara.CornerRadius(4f);")]
	[Arguments("<Border CornerRadius=\"1,2,3,4\" />", ".CornerRadius = new global::BinaryVibrance.Vysara.CornerRadius(1f, 2f, 3f, 4f);")]
	[Arguments("<Border RenderTransformOrigin=\"0.5,0.5\" />", ".RenderTransformOrigin = new global::BinaryVibrance.Vysara.Point(0.5f, 0.5f);")]
	[Arguments("<Border><Border.RenderTransform><MatrixTransform Matrix=\"1,0,0,1,10,20\" /></Border.RenderTransform></Border>", ".Matrix = new global::System.Numerics.Matrix3x2(1f, 0f, 0f, 1f, 10f, 20f);")]
	[Arguments("<TextBlock Foreground=\"Gold\" />", ".Foreground = new global::BinaryVibrance.Vysara.Media.SolidColorBrush(global::BinaryVibrance.Vysara.HdrColor.FromRgb(255, 215, 0));")]
	[Arguments("<Border><Border.Background><SolidColorBrush Color=\"Gold\" Opacity=\"0.5\" /></Border.Background></Border>", ".Color = global::BinaryVibrance.Vysara.HdrColor.FromRgb(255, 215, 0);")]
	[Arguments("<Border Width=\"5.\" />", ".Width = 5f;")]
	[Arguments("<Border HorizontalAlignment=\"Left\" />", ".HorizontalAlignment = global::BinaryVibrance.Vysara.HorizontalAlignment.Left;")]
	public void Values_convert_for_their_type(string body, string expected) =>
		Generates(body).ShouldContain(expected);

	[Test]
	[Arguments("<vysara:Badge Anchor=\"10\" />", "two numbers")]
	[Arguments("<vysara:Badge Anchor=\"1,2,3\" />", "two numbers")]
	[Arguments("<vysara:Badge Scale=\"a,b\" />", "two numbers")]
	[Arguments("<vysara:Badge Offset=\"1,2\" />", "three numbers")]
	[Arguments("<vysara:Badge Anchor=\"1e40,1\" />", "two numbers")]
	[Arguments("<Border Background=\"Reddish\" />", "named colour")]
	[Arguments("<Border Padding=\"1,2,3\" />", "one, two or four numbers")]
	[Arguments("<Border CornerRadius=\"1,2\" />", "one or four numbers")]
	[Arguments("<Border><Border.RenderTransform><MatrixTransform Matrix=\"1,0,0,1\" /></Border.RenderTransform></Border>", "six numbers")]
	[Arguments("<Border Background=\"Brushy\" />", "for a SolidColorBrush")]
	[Arguments("<Border Width=\"NaN\" />", "a number")]
	[Arguments("<Border Width=\"1e40\" />", "a number")]
	[Arguments("<Border HorizontalAlignment=\"Leftish\" />", "a member of HorizontalAlignment")]
	public void A_bad_value_is_VYSARA012_naming_the_syntax(string body, string syntax)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe("VYSARA012");
		diagnostic.GetMessage().ShouldContain(syntax);
		Line(diagnostic).ShouldBe(BodyLine);
	}

	// --- {x:Null}, {x:Static} ---

	[Test]
	[Arguments("<vysara:Badge Halo=\"{x:Null}\" />", ".Halo = null;")]
	[Arguments("<TextBlock Text=\"{x:Null}\" />", ".Text = null;")]
	[Arguments("<TextBlock Text=\"{x:Static local:Palette.Title}\" />", ".Text = global::Demo.Palette.Title;")]
	[Arguments("<Border Background=\"{x:Static local:Palette.Accent}\" />", ".Background = global::Demo.Palette.Accent;")]
	[Arguments("<Border Width=\"{x:Static local:Palette.Gap}\" />", ".Width = global::Demo.Palette.Gap;")]
	[Arguments("<Border HorizontalAlignment=\"{x:Static HorizontalAlignment.Right}\" />", ".HorizontalAlignment = global::BinaryVibrance.Vysara.HorizontalAlignment.Right;")]
	[Arguments("<Border Background=\"{x:Static Demo.Palette.Accent}\" />", ".Background = global::Demo.Palette.Accent;")]
	[Arguments("<Canvas><Border x:Name=\"S\" Canvas.Left=\"{x:Static local:Palette.Gap}\" /></Canvas>", "global::BinaryVibrance.Vysara.Controls.Canvas.SetLeft(S, global::Demo.Palette.Gap);")]
	[Arguments("<StackPanel.Resources><Style TargetType=\"Border\"><Setter Property=\"Canvas.Left\" Value=\"{x:Static local:Palette.Count}\" /></Style></StackPanel.Resources>", "Value = (float)global::Demo.Palette.Count }")] // boxed, so C# converts nothing
	[Arguments("<Border x:Name=\"S\"><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualState x:Name=\"A\"><VisualState.Setters><Setter Target=\"S.(Canvas.Left)\" Value=\"{x:Static local:Palette.Count}\" /></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></Border>", ".Value = (float)global::Demo.Palette.Count;")]
	public void Value_markup_resolves_at_compile_time(string body, string expected) =>
		Generates(body).ShouldContain(expected);

	[Test]
	[Arguments("<Border Width=\"{x:Null}\" />", "VYSARA012")]
	[Arguments("<Border Width=\"{x:Static local:Palette.Nope}\" />", "VYSARA017")]
	[Arguments("<Border Width=\"{x:Static Nope.Member}\" />", "VYSARA017")]
	[Arguments("<Border Width=\"{x:Static local:Palette.Title}\" />", "VYSARA012")]
	[Arguments("<Border Background=\"{x:Static local:Palette.Ink}\" />", "VYSARA012")] // a colour is not a brush
	public void Bad_value_markup_is_an_error_at_its_line(string body, string id)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe(id);
		Line(diagnostic).ShouldBe(BodyLine);
	}

	// --- Attached properties ---

	[Test]
	[Arguments("<Grid><Border Grid.Row=\"x\" /></Grid>", "VYSARA012")]
	[Arguments("<Grid><Border Grid.Bogus=\"1\" /></Grid>", "VYSARA004")]
	[Arguments("<Border Nope.Row=\"1\" />", "VYSARA003")]
	[Arguments("<Border vysara:Glow.Radius=\"wide\" />", "VYSARA012")]
	[Arguments("<Border local:Tile.Kept=\"a\" />", "VYSARA004")] // its setter is private
	[Arguments("<Border><local:Tile.Kept>a</local:Tile.Kept></Border>", "VYSARA004")]
	public void A_bad_attached_property_is_an_error_not_a_warning(string body, string id)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe(id);
		Line(diagnostic).ShouldBe(BodyLine);
	}

	// --- Resources ---

	[Test]
	public void Merged_dictionaries_and_attached_setters_emit_and_compile()
	{
		var code = Generates("""
			<StackPanel.Resources>
			  <ResourceDictionary>
			    <ResourceDictionary.MergedDictionaries>
			      <ResourceDictionary>
			        <Style x:Key="Base" TargetType="TextBlock"><Setter Property="FontSize" Value="18" /></Style>
			      </ResourceDictionary>
			    </ResourceDictionary.MergedDictionaries>
			    <Style x:Key="Derived" TargetType="TextBlock" BasedOn="{StaticResource Base}">
			      <Setter Property="Canvas.Left" Value="3" />
			      <Setter Property="vysara:Glow.Radius"><Setter.Value>2</Setter.Value></Setter>
			    </Style>
			  </ResourceDictionary>
			</StackPanel.Resources>
			<Border><TextBlock x:Name="T" Style="{StaticResource Derived}" /></Border>
			""");
		code.ShouldContain("Root.Resources.MergedDictionaries.Clear();");
		code.ShouldContain("Root.Resources.MergedDictionaries.Add(__merged");
		code.ShouldContain("Property = global::BinaryVibrance.Vysara.Controls.Canvas.LeftProperty, Value = 3f");
		code.ShouldContain("Property = global::BinaryVibrance.Vysara.Extensions.Glow.RadiusProperty, Value = 2f");
		// The lookup reaches the markup ancestor that declared the resources: nothing is parented yet.
		code.ShouldContain("T.Style = (T.FindResource(\"Derived\") ?? Root.FindResource(\"Derived\")) as global::BinaryVibrance.Vysara.Style;");
	}

	[Test]
	[Arguments("<StackPanel.Resources><ResourceDictionary Source=\"Theme.xaml\" /></StackPanel.Resources>", "VYSARA020")]
	[Arguments("<StackPanel.Resources><ResourceDictionary><ResourceDictionary.MergedDictionaries><Style x:Key=\"S\" TargetType=\"Border\" /></ResourceDictionary.MergedDictionaries></ResourceDictionary></StackPanel.Resources>", "VYSARA020")]
	[Arguments("<StackPanel.Resources><Style x:Key=\"S\" TargetType=\"Border\"><Setter Property=\"Canvas.Bogus\" Value=\"1\" /></Style></StackPanel.Resources>", "VYSARA018")]
	[Arguments("<StackPanel.Resources><Style x:Key=\"S\" TargetType=\"Border\" BasedOn=\"Base\" /></StackPanel.Resources>", "VYSARA007")]
	public void A_bad_resource_form_is_an_error(string body, string id) =>
		Fails(body).Id.ShouldBe(id);

	// --- Directives ---

	[Test]
	public void X_FieldModifier_sets_the_named_elements_field_as_WinUI_reads_it()
	{
		var code = Generates("""
			<TextBlock x:Name="A" x:FieldModifier="Public" />
			<TextBlock x:Name="B" x:FieldModifier="private" Text="{x:Bind Caption, Mode=OneWay}" />
			<TextBlock x:Name="C" x:FieldModifier="Friend" />
			<TextBlock x:Name="D" x:FieldModifier="protected" />
			<TextBlock x:Name="E" />
			""");
		code.ShouldContain("public BinaryVibrance.Vysara.Controls.TextBlock A = null!;");
		code.ShouldContain("private BinaryVibrance.Vysara.Controls.TextBlock B = null!;");
		code.ShouldContain("internal BinaryVibrance.Vysara.Controls.TextBlock C = null!;");
		code.ShouldContain("protected BinaryVibrance.Vysara.Controls.TextBlock D = null!;");
		code.ShouldContain("internal BinaryVibrance.Vysara.Controls.TextBlock E = null!;");
	}

	[Test]
	public void An_x_FieldModifier_WinUI_does_not_take_is_VYSARA017_at_its_line()
	{
		var diagnostic = Fails("""<TextBlock x:Name="A" x:FieldModifier="sealed" />""");
		diagnostic.Id.ShouldBe("VYSARA017");
		Line(diagnostic).ShouldBe(BodyLine);
	}

	[Test]
	public void X_Uid_is_ignored_with_a_warning_and_the_text_shows()
	{
		var xaml = View("""<TextBlock x:Uid="Greeting" Text="hi" />""");
		var result = XamlGeneratorHarness.Run(xaml, CodeBehind);
		var diagnostic = result.Diagnostics.ShouldHaveSingleItem();
		diagnostic.Id.ShouldBe("VYSARA013");
		diagnostic.Severity.ShouldBe(DiagnosticSeverity.Warning);
		diagnostic.GetMessage().ShouldContain("x:Uid 'Greeting'");
		Line(diagnostic).ShouldBe(BodyLine);
		result.AllGeneratedText().ShouldContain(".Text = \"hi\";");
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind).ShouldBeEmpty();
	}

	[Test]
	[Arguments("<ItemsControl><ItemsControl.ItemTemplate><DataTemplate x:DataType=\"local:Caption\" x:DefaultBindMode=\"OneWay\"><TextBlock /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>", "VYSARA025")]
	[Arguments("<ItemsControl><ItemsControl.ItemTemplate><DataTemplate x:Phase=\"1\"><TextBlock /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>", "VYSARA025")]
	[Arguments("<ContentControl><ContentControl.Template><ControlTemplate x:DataType=\"local:Caption\"><Border /></ControlTemplate></ContentControl.Template></ContentControl>", "VYSARA025")]
	[Arguments("<ContentControl><ContentControl.Template><ControlTemplate Width=\"4\"><Border /></ControlTemplate></ContentControl.Template></ContentControl>", "VYSARA025")]
	[Arguments("<ContentControl><ContentControl.Template><ControlTemplate><ControlTemplate.Resources /><Border /></ControlTemplate></ContentControl.Template></ContentControl>", "VYSARA020")]
	[Arguments("<StackPanel.Resources><ControlTemplate x:Key=\"T\" x:DefaultBindMode=\"OneWay\"><Border /></ControlTemplate></StackPanel.Resources>", "VYSARA025")]
	public void What_a_template_element_carries_and_does_not_build_is_an_error_at_its_line(string body, string id)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe(id);
		Line(diagnostic).ShouldBe(BodyLine);
	}

	// --- Construction and setters ---

	[Test]
	public void A_struct_and_a_constructor_the_generated_class_reaches_are_built()
	{
		var code = Generates("""<StackPanel.Resources><local:Pair x:Key="P" A="1" /></StackPanel.Resources><local:Hidden />""");
		code.ShouldContain("new Demo.Pair();");
		code.ShouldContain(".A = 1f;");
		code.ShouldContain("new Demo.Hidden();");
	}

	[Test]
	public void A_named_struct_is_kept_in_a_field_that_starts_at_its_default()
	{
		var xaml = View("""<StackPanel.Resources><local:Pair x:Name="Named" x:Key="P" A="2" /></StackPanel.Resources>""");
		XamlGeneratorHarness.Run(xaml, CodeBehind).AllGeneratedText().ShouldContain("internal Demo.Pair Named = default;");
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind).ShouldBeEmpty();
	}

	[Test]
	public void An_element_whose_constructor_the_generated_class_cannot_reach_is_VYSARA025() =>
		Fails("<local:Closed />").Id.ShouldBe("VYSARA025");

	[Test]
	public void A_setter_the_generated_class_reaches_is_set_as_an_attribute_and_as_a_property_element()
	{
		var code = Generates("""<local:Gate Inside="1" /><local:Gate><local:Gate.Inside>2</local:Gate.Inside></local:Gate>""");
		code.ShouldContain(".Inside = 1f;");
		code.ShouldContain(".Inside = 2f;");
	}

	[Test]
	[Arguments("<local:Gate Shut=\"1\" />", "private setter")]
	[Arguments("<local:Gate><local:Gate.Shut>1</local:Gate.Shut></local:Gate>", "private setter")]
	[Arguments("<local:Gate Built=\"1\" />", "init-only")]
	[Arguments("<local:Gate><local:Gate.Built>1</local:Gate.Built></local:Gate>", "init-only")]
	[Arguments("<local:Level Depth=\"1\" />", "protected setter")]
	public void A_setter_the_generated_class_cannot_call_is_VYSARA025_at_its_line(string body, string reason)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe("VYSARA025");
		diagnostic.GetMessage().ShouldContain(reason);
		Line(diagnostic).ShouldBe(BodyLine);
	}

	[Test]
	[Arguments(" Depth=\"2\" />")]
	[Arguments("><local:Level.Depth>2</local:Level.Depth></local:Level>")]
	public void A_protected_setter_is_set_on_an_unsealed_root_which_the_generated_class_derives_from(string depth)
	{
		var xaml = """
			<local:Level xmlns="https://github.com/AtomicBlom/Vysara/ui"
			             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			             xmlns:local="using:Demo"
			             x:Class="Demo.W"
			""" + depth;
		var codeBehind = CodeBehind.Replace("public partial class V", "public partial class W { } public partial class V");
		var result = XamlGeneratorHarness.Run(xaml, codeBehind);
		result.Diagnostics.ShouldBeEmpty();
		result.AllGeneratedText().ShouldContain("this.Depth = 2f;");
		XamlGeneratorHarness.CompileErrors(xaml, codeBehind).ShouldBeEmpty();
	}

	[Test]
	public void An_internal_setter_is_set_where_the_library_gives_the_view_access_to_its_internals()
	{
		var library = XamlGeneratorHarness.Library("Lib", $$"""
			[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("{{XamlGeneratorHarness.AssemblyName}}")]
			namespace Lib { public sealed class Dial : BinaryVibrance.Vysara.Controls.ContentControl { public float Turn { get; internal set; } } }
			""");
		var xaml = View("""<lib:Dial xmlns:lib="using:Lib" Turn="3" />""");
		var result = XamlGeneratorHarness.Run(xaml, CodeBehind, libraries: [library]);
		result.Diagnostics.ShouldBeEmpty();
		result.AllGeneratedText().ShouldContain(".Turn = 3f;");
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind, libraries: [library]).ShouldBeEmpty();
	}

	// --- Ignorable markup and extra children in the forms that take one ---

	[Test]
	public void Design_time_markup_beside_a_template_a_panel_or_a_storyboard_is_skipped()
	{
		var code = Generates("""
			<ItemsControl>
			  <ItemsControl.ItemsPanel><d:ItemsPanelTemplate /><ItemsPanelTemplate><d:Border /><VirtualizingStackPanel /></ItemsPanelTemplate></ItemsControl.ItemsPanel>
			  <ItemsControl.ItemTemplate><d:DataTemplate /><DataTemplate><TextBlock /></DataTemplate></ItemsControl.ItemTemplate>
			</ItemsControl>
			<Border x:Name="Fade" />
			<ContentControl>
			  <VisualStateManager.VisualStateGroups>
			    <VisualStateGroup x:Name="G">
			      <VisualState x:Name="A">
			        <VisualState.Storyboard><d:Storyboard /><Storyboard><DoubleAnimation Storyboard.TargetName="Fade" Storyboard.TargetProperty="Opacity" To="0" /></Storyboard></VisualState.Storyboard>
			      </VisualState>
			    </VisualStateGroup>
			  </VisualStateManager.VisualStateGroups>
			</ContentControl>
			""");
		code.ShouldContain("new BinaryVibrance.Vysara.Controls.VirtualizingStackPanel()");
		code.ShouldContain("new global::BinaryVibrance.Vysara.Animation.DoubleAnimation");
	}

	// --- An app's own properties named as Vysara's templates are ---

	[Test]
	[Arguments("Template")]
	[Arguments("ItemTemplate")]
	[Arguments("ContentTemplate")]
	[Arguments("ItemsPanel")]
	public void A_property_named_as_a_template_but_of_another_type_is_set_as_any_other(string name)
	{
		static string Letter(string property) => $"<StackPanel.Resources><local:Letter x:Key=\"L\">{property}</local:Letter></StackPanel.Resources>";

		Generates(Letter($"<local:Letter.{name}>Dear reader</local:Letter.{name}>")).ShouldContain($".{name} = \"Dear reader\";");

		var template = Fails(Letter($"\n<local:Letter.{name}><DataTemplate><Border /></DataTemplate></local:Letter.{name}>"));
		template.Id.ShouldBe("VYSARA020");
		Line(template).ShouldBe(BodyLine + 1);

		var twice = Fails(Letter($"<local:Letter.{name}>a</local:Letter.{name}>\n<local:Letter.{name}>b</local:Letter.{name}>"));
		twice.Id.ShouldBe("VYSARA025");
		Line(twice).ShouldBe(BodyLine + 1);
	}

	/// <summary>An app's property that can hold the template its name stands for takes one, and whatever else it can hold, an
	/// object of the app's own class of a template's name included.</summary>
	[Test]
	[Arguments("Template", "<ControlTemplate><Border /></ControlTemplate>", "new global::BinaryVibrance.Vysara.Controls.ControlTemplate {")]
	[Arguments("ItemTemplate", "<DataTemplate><Border /></DataTemplate>", "new global::BinaryVibrance.Vysara.Controls.DataTemplate {")]
	[Arguments("ContentTemplate", "<DataTemplate><Border /></DataTemplate>", "new global::BinaryVibrance.Vysara.Controls.DataTemplate {")]
	[Arguments("ItemsPanel", "<ItemsPanelTemplate><StackPanel /></ItemsPanelTemplate>", "new global::BinaryVibrance.Vysara.Controls.ItemsPanelTemplate {")]
	[Arguments("Template", "<SolidColorBrush Color=\"Red\" />", "SolidColorBrush(")]
	[Arguments("Template", "<local:ControlTemplate />", "new Demo.ControlTemplate()")]
	[Arguments("ItemsPanel", "any text", "\"any text\"")]
	public void An_apps_property_that_can_hold_a_template_takes_one_or_anything_else_it_can_hold(string name, string value, string expected) =>
		Generates($"<StackPanel.Resources><local:Slot x:Key=\"L\"><local:Slot.{name}>{value}</local:Slot.{name}></local:Slot></StackPanel.Resources>")
			.ShouldContain(expected);

	/// <summary>One of Vysara's other templates, or a second one, is reported at its line, and not as a template that can't hold
	/// what is in it.</summary>
	[Test]
	[Arguments("Template", "\n<DataTemplate><Border /></DataTemplate>", "holding a DataTemplate (it takes one ControlTemplate)")]
	[Arguments("ItemTemplate", "\n<ControlTemplate><Border /></ControlTemplate>", "holding a ControlTemplate (it takes one DataTemplate)")]
	[Arguments("ItemsPanel", "<ItemsPanelTemplate><StackPanel /></ItemsPanelTemplate>\n<ItemsPanelTemplate><StackPanel /></ItemsPanelTemplate>", "holding a ItemsPanelTemplate (it takes one ItemsPanelTemplate)")]
	public void An_apps_property_that_can_hold_a_template_takes_the_one_it_is_named_for(string name, string value, string message)
	{
		var diagnostic = Fails($"<StackPanel.Resources><local:Slot x:Key=\"L\"><local:Slot.{name}>{value}</local:Slot.{name}></local:Slot></StackPanel.Resources>");
		diagnostic.Id.ShouldBe("VYSARA020");
		diagnostic.GetMessage().ShouldContain(message);
		Line(diagnostic).ShouldBe(BodyLine + 1);
	}

	[Test]
	[Arguments("<ItemsControl><ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel /></ItemsPanelTemplate><ItemsPanelTemplate><StackPanel /></ItemsPanelTemplate></ItemsControl.ItemsPanel></ItemsControl>")]
	[Arguments("<ItemsControl><ItemsControl.ItemsPanel><Border /><ItemsPanelTemplate><StackPanel /></ItemsPanelTemplate></ItemsControl.ItemsPanel></ItemsControl>")]
	[Arguments("<ItemsControl><ItemsControl.ItemTemplate><DataTemplate><TextBlock /></DataTemplate><DataTemplate><TextBlock /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>")]
	[Arguments("<ContentControl><ContentControl.Template><ControlTemplate><Border /></ControlTemplate><Border /></ContentControl.Template></ContentControl>")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualState x:Name=\"A\"><VisualState.Storyboard><Storyboard /><Storyboard /></VisualState.Storyboard></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualState x:Name=\"A\"><VisualState.Storyboard /></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>")]
	public void A_second_child_where_one_is_taken_is_VYSARA020_at_its_line(string body)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe("VYSARA020");
		Line(diagnostic).ShouldBe(BodyLine);
	}

	// --- Grid definitions ---

	[Test]
	public void A_definitions_size_is_read_from_a_property_element()
	{
		var code = Generates("""<Grid><Grid.RowDefinitions><RowDefinition><RowDefinition.Height>Auto</RowDefinition.Height></RowDefinition></Grid.RowDefinitions><Grid.ColumnDefinitions><ColumnDefinition><ColumnDefinition.Width>2*</ColumnDefinition.Width></ColumnDefinition></Grid.ColumnDefinitions></Grid>""");
		code.ShouldContain(".RowDefinitions.Add(global::BinaryVibrance.Vysara.GridLength.Auto);");
		code.ShouldContain(".ColumnDefinitions.Add(global::BinaryVibrance.Vysara.GridLength.Stars(2f));");
	}

	[Test]
	[Arguments("<Grid><Grid.RowDefinitions><RowDefinition><RowDefinition.MinHeight>40</RowDefinition.MinHeight></RowDefinition></Grid.RowDefinitions></Grid>", "VYSARA025")]
	[Arguments("<Grid><Grid.ColumnDefinitions><ColumnDefinition Width=\"*\"><ColumnDefinition.Width>Auto</ColumnDefinition.Width></ColumnDefinition></Grid.ColumnDefinitions></Grid>", "VYSARA025")]
	[Arguments("<Grid><Grid.RowDefinitions><RowDefinition><RowDefinition.Height><Border /></RowDefinition.Height></RowDefinition></Grid.RowDefinitions></Grid>", "VYSARA020")]
	[Arguments("<Grid><Grid.RowDefinitions><RowDefinition><RowDefinition.Height>tall</RowDefinition.Height></RowDefinition></Grid.RowDefinitions></Grid>", "VYSARA012")]
	public void A_definition_property_element_other_than_its_size_is_reported_not_dropped(string body, string id)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe(id);
		Line(diagnostic).ShouldBe(BodyLine);
	}

	// --- Attributes on markup that is read rather than built: a style, its setters, property elements ---

	// Markup with an attribute, `{0}`, on its third line.
	private const string OnStyle = "<StackPanel.Resources>\n<Style x:Key=\"S\" TargetType=\"Border\"\n{0} />\n</StackPanel.Resources>";
	private const string OnSetter = "<StackPanel.Resources><Style x:Key=\"S\" TargetType=\"Border\">\n<Setter Property=\"Opacity\" Value=\"1\"\n{0} />\n</Style></StackPanel.Resources>";
	private const string OnPropertyElement = "<Border>\n<Border.Padding\n{0}>1</Border.Padding>\n</Border>";

	[Test]
	[Arguments(OnStyle, "Nope=\"1\"", "VYSARA004", "'Style' has no settable property 'Nope'")]
	[Arguments(OnStyle, "Grid.Row=\"1\"", "VYSARA004", "'Style' has no settable property 'Grid.Row'")]
	[Arguments(OnStyle, "vysara:Glow.Radius=\"1\"", "VYSARA004", "'Style' has no settable property 'Glow.Radius'")]
	[Arguments(OnStyle, "x:Name=\"Named\"", "VYSARA025", "'x:Name' on <Style>")]
	[Arguments(OnStyle, "x:Load=\"False\"", "VYSARA025", "'x:Load' on <Style>")]
	[Arguments(OnSetter, "Nope=\"1\"", "VYSARA004", "'Setter' has no settable property 'Nope'")]
	[Arguments(OnSetter, "Grid.Row=\"1\"", "VYSARA004", "'Setter' has no settable property 'Grid.Row'")]
	[Arguments(OnSetter, "x:Load=\"False\"", "VYSARA025", "'x:Load' on <Setter>")]
	[Arguments(OnSetter, "Target=\"Box.Opacity\"", "VYSARA025", "names its property with Property")]
	[Arguments(OnPropertyElement, "Nope=\"1\"", "VYSARA025", "'Nope' on <Border.Padding>")]
	[Arguments(OnPropertyElement, "Grid.Row=\"1\"", "VYSARA025", "'Grid.Row' on <Border.Padding>")]
	[Arguments(OnPropertyElement, "x:Name=\"Named\"", "VYSARA025", "'x:Name' on <Border.Padding>")]
	[Arguments(OnPropertyElement, "x:Key=\"Named\"", "VYSARA025", "'x:Key' on <Border.Padding>")]
	public void An_attribute_that_read_markup_does_not_take_is_an_error_at_its_line(string markup, string attribute, string id, string message)
	{
		var diagnostic = Fails(string.Format(markup, attribute));
		diagnostic.Id.ShouldBe(id);
		diagnostic.GetMessage().ShouldContain(message);
		Line(diagnostic).ShouldBe(BodyLine + 2);
	}

	[Test]
	[Arguments("<TextBlock><vysara:TextEffects.OutlineBrush{0}><SolidColorBrush Color=\"Red\" /></vysara:TextEffects.OutlineBrush></TextBlock>")]
	[Arguments("<Border><Canvas.Left{0}>1</Canvas.Left></Border>")]
	[Arguments("<StackPanel><StackPanel.Children{0}><Border /></StackPanel.Children></StackPanel>")]
	[Arguments("<Border><Border.Resources{0}><Style TargetType=\"Border\" /></Border.Resources></Border>")]
	[Arguments("<StackPanel.Resources><ResourceDictionary><ResourceDictionary.MergedDictionaries{0} /></ResourceDictionary></StackPanel.Resources>")]
	[Arguments("<StackPanel.Resources><Style TargetType=\"Border\"><Setter Property=\"Opacity\"><Setter.Value{0}>1</Setter.Value></Setter></Style></StackPanel.Resources>")]
	[Arguments("<ContentControl><ContentControl.Template{0}><ControlTemplate><Border /></ControlTemplate></ContentControl.Template></ContentControl>")]
	[Arguments("<ContentControl><ContentControl.Template><ControlTemplate><Border><Border.Padding{0}>1</Border.Padding></Border></ControlTemplate></ContentControl.Template></ContentControl>")]
	[Arguments("<ItemsControl><ItemsControl.ItemTemplate{0}><DataTemplate><Border /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>")]
	[Arguments("<ItemsControl><ItemsControl.ItemsPanel{0}><ItemsPanelTemplate><StackPanel /></ItemsPanelTemplate></ItemsControl.ItemsPanel></ItemsControl>")]
	[Arguments("<Grid><Grid.RowDefinitions{0}><RowDefinition /></Grid.RowDefinitions></Grid>")]
	[Arguments("<Grid><Grid.RowDefinitions><RowDefinition><RowDefinition.Height{0}>Auto</RowDefinition.Height></RowDefinition></Grid.RowDefinitions></Grid>")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups{0} /></ContentControl>")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualStateGroup.Transitions{0} /></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualState x:Name=\"A\"><VisualState.Setters{0} /></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualState x:Name=\"A\"><VisualState.Storyboard{0}><Storyboard /></VisualState.Storyboard></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>")]
	public void No_property_element_takes_an_attribute(string body)
	{
		var diagnostic = Fails(string.Format(body, "\nNope=\"1\""));
		diagnostic.Id.ShouldBe("VYSARA025");
		diagnostic.GetMessage().ShouldStartWith("'Nope' on <");
		Line(diagnostic).ShouldBe(BodyLine + 1);
	}

	[Test]
	[Arguments(OnStyle)]
	[Arguments(OnSetter)]
	[Arguments(OnPropertyElement)]
	public void Read_markup_keeps_design_time_and_namespace_attributes_and_warns_of_x_Uid_and_foreign_ones(string markup)
	{
		Generates(string.Format(markup, "d:Nope=\"1\" d:Grid.Row=\"1\" xmlns:e=\"urn:e\" mc:Ignorable=\"e\" e:Nope=\"1\""));
		foreach (var ignored in new[] { "x:Uid=\"Greeting\"", "f:Nope=\"1\"", "xml:space=\"preserve\"" })
		{
			var diagnostic = XamlGeneratorHarness.Run(View(string.Format(markup, ignored)), CodeBehind).Diagnostics.ShouldHaveSingleItem();
			(diagnostic.Id, diagnostic.Severity).ShouldBe(("VYSARA013", DiagnosticSeverity.Warning));
			Line(diagnostic).ShouldBe(BodyLine + 2);
		}
	}

	[Test]
	[Arguments("<Setter Property=\"Opacity\"><Setter.Value>1</Setter.Value>\n<Setter.Value>0</Setter.Value></Setter>", "Setter holding a Setter.Value")]
	[Arguments("<Setter Property=\"Opacity\" Value=\"1\">\n<Border /></Setter>", "Setter holding a Border")]
	[Arguments("<Setter Property=\"Background\">\n<SolidColorBrush Color=\"Red\" /></Setter>", "Setter holding a SolidColorBrush (it takes one Setter.Value)")]
	public void What_a_styles_setter_holds_beside_its_value_is_VYSARA020_at_its_line(string setter, string message)
	{
		var diagnostic = Fails($"<StackPanel.Resources><Style TargetType=\"Border\">{setter}</Style></StackPanel.Resources>");
		diagnostic.Id.ShouldBe("VYSARA020");
		diagnostic.GetMessage().ShouldContain(message);
		Line(diagnostic).ShouldBe(BodyLine + 1);
	}

	// --- A property set twice ---

	[Test]
	[Arguments("<Border Padding=\"1\">\n<Border.Padding>2</Border.Padding></Border>", "Border.Padding")]
	[Arguments("<Border Background=\"Red\">\n<Border.Background><SolidColorBrush Color=\"Red\" /></Border.Background></Border>", "Border.Background")]
	[Arguments("<TextBlock Text=\"{x:Bind Caption}\">\n<TextBlock.Text>b</TextBlock.Text></TextBlock>", "TextBlock.Text")]
	[Arguments("<Border Canvas.Left=\"1\">\n<Canvas.Left>2</Canvas.Left></Border>", "Canvas.Left")]
	[Arguments("<Border vysara:Glow.Radius=\"1\">\n<vysara:Glow.Radius>2</vysara:Glow.Radius></Border>", "Glow.Radius")]
	[Arguments("<Border><Border.Padding>1</Border.Padding>\n<Border.Padding>2</Border.Padding></Border>", "Border.Padding")]
	[Arguments("<Border><Canvas.Left>1</Canvas.Left>\n<Canvas.Left>2</Canvas.Left></Border>", "Canvas.Left")]
	[Arguments("<Border><Border.Child><TextBlock /></Border.Child>\n<TextBlock /></Border>", "Border.Child")]
	[Arguments("<Border><TextBlock />\n<TextBlock /></Border>", "Border.Child")]
	[Arguments("<Button Content=\"a\">\n<TextBlock /></Button>", "Button.Content")]
	[Arguments("<Button Template=\"{StaticResource T}\">\n<Button.Template><ControlTemplate><Border /></ControlTemplate></Button.Template></Button>", "Button.Template")]
	[Arguments("<Button><Button.Template><ControlTemplate><Border /></ControlTemplate></Button.Template>\n<Control.Template><ControlTemplate><Border /></ControlTemplate></Control.Template></Button>", "Button.Template")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups />\n<VisualStateManager.VisualStateGroups /></ContentControl>", "VisualStateManager.VisualStateGroups")]
	[Arguments("<TextBlock x:Name=\"Named\"\nName=\"Other\" />", "TextBlock.Name")]
	[Arguments("<ContentControl><ContentControl.Template><ControlTemplate><Border Padding=\"1\">\n<Border.Padding>2</Border.Padding></Border></ControlTemplate></ContentControl.Template></ContentControl>", "Border.Padding")]
	public void A_property_set_twice_on_one_element_is_VYSARA025_at_the_second(string body, string property)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe("VYSARA025");
		diagnostic.GetMessage().ShouldStartWith($"Setting {property} twice");
		Line(diagnostic).ShouldBe(BodyLine + 1);
	}

	/// <summary>Only a value that would be lost is a mistake: a collection keeps what each form adds to it, and an element
	/// inside another has properties of its own.</summary>
	[Test]
	public void A_collection_filled_in_two_places_and_a_property_set_on_two_elements_are_no_mistake()
	{
		var code = Generates("""
			<StackPanel Width="1"><StackPanel.Children><Border Width="1" Padding="1" Canvas.Left="1" /></StackPanel.Children><Border Padding="2"><Canvas.Left>2</Canvas.Left><d:Border /><TextBlock /></Border></StackPanel>
			<Border><Border.Resources><Style x:Key="A" TargetType="Border" /></Border.Resources><Border.Resources><Style x:Key="B" TargetType="Border" /></Border.Resources></Border>
			""");
		code.ShouldContain(".Resources.Add(\"A\"");
		code.ShouldContain(".Resources.Add(\"B\"");
	}

	// --- BasedOn ---

	// Where a style, `{1}` on the second line, finds the resource it is based on, `{0}`.
	private const string InOneDictionary = "<StackPanel.Resources>{0}\n{1}</StackPanel.Resources>";
	private const string FromMerged = "<StackPanel.Resources><ResourceDictionary><ResourceDictionary.MergedDictionaries><ResourceDictionary>{0}</ResourceDictionary></ResourceDictionary.MergedDictionaries>\n{1}</ResourceDictionary></StackPanel.Resources>";
	private const string FromAbove = "<StackPanel.Resources>{0}</StackPanel.Resources><Border><Border.Resources>\n{1}</Border.Resources></Border>";
	private const string InATemplate = "<ContentControl><ContentControl.Template><ControlTemplate><Border><Border.Resources>{0}\n{1}</Border.Resources></Border></ControlTemplate></ContentControl.Template></ContentControl>";
	private const string TextStyle = "<Style x:Key=\"T\" TargetType=\"TextBlock\" />";
	private const string BorderStyle = "<Style x:Key=\"T\" TargetType=\"Border\" />";
	private const string BasedOnT = "<Style x:Key=\"S\" TargetType=\"Border\" BasedOn=\"{StaticResource T}\" />";

	[Test]
	[Arguments(InOneDictionary, TextStyle, "'T' is for TextBlock")]
	[Arguments(FromMerged, TextStyle, "'T' is for TextBlock")]
	[Arguments(FromAbove, TextStyle, "'T' is for TextBlock")]
	[Arguments(InATemplate, TextStyle, "'T' is for TextBlock")]
	[Arguments(InOneDictionary, "<SolidColorBrush x:Key=\"T\" Color=\"Red\" />", "'T' is no style")]
	public void A_BasedOn_that_names_no_style_for_the_type_or_a_base_of_it_is_VYSARA012_at_its_line(string where, string resource, string message)
	{
		var diagnostic = Fails(string.Format(where, resource, BasedOnT));
		diagnostic.Id.ShouldBe("VYSARA012");
		diagnostic.GetMessage().ShouldEndWith($"expected a style for Border or a base of it; {message}");
		Line(diagnostic).ShouldBe(BodyLine + 1);
	}

	/// <summary>A key is looked up as it is at run time, nearest first and an element's own dictionary before those merged
	/// into it, and one that isn't found in the view may be the application's.</summary>
	[Test]
	[Arguments(InOneDictionary, "<Style x:Key=\"T\" TargetType=\"FrameworkElement\" />")]
	[Arguments(FromMerged, BorderStyle)]
	[Arguments(FromAbove, BorderStyle)]
	[Arguments(InOneDictionary, "")]
	[Arguments("<StackPanel.Resources>" + TextStyle + "</StackPanel.Resources><Border><Border.Resources>{0}{1}</Border.Resources></Border>", BorderStyle)]
	[Arguments("<StackPanel.Resources><ResourceDictionary>{0}<ResourceDictionary.MergedDictionaries><ResourceDictionary>" + TextStyle + "</ResourceDictionary></ResourceDictionary.MergedDictionaries>{1}</ResourceDictionary></StackPanel.Resources>", BorderStyle)]
	[Arguments("<StackPanel.Resources><ResourceDictionary><ResourceDictionary.MergedDictionaries><ResourceDictionary>" + TextStyle + "</ResourceDictionary><ResourceDictionary>{0}</ResourceDictionary></ResourceDictionary.MergedDictionaries>{1}</ResourceDictionary></StackPanel.Resources>", BorderStyle)]
	[Arguments("<Border><Border.Resources>{0}</Border.Resources></Border><Border><Border.Resources>{1}</Border.Resources></Border>", TextStyle)]
	public void A_BasedOn_that_may_name_a_style_for_the_type_or_a_base_of_it_is_let_through(string where, string resource) =>
		Generates(string.Format(where, resource, BasedOnT));

	/// <summary>A view needn't name its base in its code-behind, so a style for one, or for a class that derives from one, may
	/// be based on a style for a base it can't be seen to have. This view has a sealed root, so it derives from nothing.</summary>
	[Test]
	[Arguments("local:Card", "ContentControl", null)]
	[Arguments("local:Card", "TextBlock", "VYSARA012")] // sealed, so no view is one
	[Arguments("local:BigCard", "ContentControl", null)]
	[Arguments("local:BigCard", "TextBlock", "VYSARA012")]
	[Arguments("local:BigV", "ContentControl", "VYSARA012")]
	public void A_style_for_a_view_whose_code_behind_names_no_base_may_be_based_on_one_for_its_base(string type, string baseType, string? id)
	{
		var xaml = View($$"""<StackPanel.Resources><Style x:Key="T" TargetType="{{baseType}}" /><Style TargetType="{{type}}" BasedOn="{StaticResource T}" /></StackPanel.Resources>""");
		XamlGeneratorHarness.Run(xaml, "namespace Demo { public partial class V { } public partial class Card { } public class BigCard : Card { } public class BigV : V { } }").DiagnosticIds()
			.ShouldBe(id is null ? [] : [id]);
	}

	// --- Text in markup that holds only elements ---

	// A visual state holding `{0}`, and a dictionary merged into another holding it.
	private const string InAState = "<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualState x:Name=\"A\">{0}</VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>";
	private const string InAMergedDictionary = "<StackPanel.Resources><ResourceDictionary><ResourceDictionary.MergedDictionaries><ResourceDictionary>{0}</ResourceDictionary></ResourceDictionary.MergedDictionaries></ResourceDictionary></StackPanel.Resources>";

	/// <summary>The text is on a line of its own, below the tag it is in, and is reported where it is.</summary>
	[Test]
	[Arguments("<StackPanel.Resources><Style TargetType=\"Border\">{0}<Setter Property=\"Opacity\" Value=\"1\" /></Style></StackPanel.Resources>", "Style")]
	[Arguments("<StackPanel.Resources><Style TargetType=\"Border\"><Setter Property=\"Opacity\" Value=\"1\">{0}</Setter></Style></StackPanel.Resources>", "Setter")]
	[Arguments("<StackPanel.Resources>{0}<Style TargetType=\"Border\" /></StackPanel.Resources>", "StackPanel.Resources")]
	[Arguments("<StackPanel.Resources><ResourceDictionary>{0}</ResourceDictionary></StackPanel.Resources>", "ResourceDictionary")]
	[Arguments("<StackPanel.Resources><ResourceDictionary><ResourceDictionary.MergedDictionaries>{0}</ResourceDictionary.MergedDictionaries></ResourceDictionary></StackPanel.Resources>", "ResourceDictionary.MergedDictionaries")]
	[Arguments(InAMergedDictionary, "ResourceDictionary")]
	[Arguments("<Grid><Grid.RowDefinitions><RowDefinition />{0}</Grid.RowDefinitions></Grid>", "Grid.RowDefinitions")]
	[Arguments("<Grid><Grid.ColumnDefinitions>{0}</Grid.ColumnDefinitions></Grid>", "Grid.ColumnDefinitions")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups>{0}</VisualStateManager.VisualStateGroups></ContentControl>", "VisualStateManager.VisualStateGroups")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\">{0}<VisualState x:Name=\"A\" /></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>", "VisualStateGroup")]
	[Arguments(InAState, "VisualState")]
	[Arguments("<Border x:Name=\"Box\"><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualState x:Name=\"A\"><VisualState.Setters><Setter Target=\"Box.Opacity\" Value=\"1\">{0}</Setter></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></Border>", "Setter")]
	[Arguments("<ContentControl><ContentControl.Template><ControlTemplate>{0}<Border /></ControlTemplate></ContentControl.Template></ContentControl>", "ControlTemplate")]
	[Arguments("<ItemsControl><ItemsControl.ItemTemplate><DataTemplate><Border />{0}</DataTemplate></ItemsControl.ItemTemplate></ItemsControl>", "DataTemplate")]
	[Arguments("<ItemsControl><ItemsControl.ItemsPanel><ItemsPanelTemplate>{0}<StackPanel /></ItemsPanelTemplate></ItemsControl.ItemsPanel></ItemsControl>", "ItemsPanelTemplate")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualState x:Name=\"A\"><VisualState.Setters>{0}</VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>", "VisualState.Setters")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualStateGroup.Transitions>{0}</VisualStateGroup.Transitions></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>", "VisualStateGroup.Transitions")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualStateGroup.Transitions><VisualTransition>{0}</VisualTransition></VisualStateGroup.Transitions></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>", "VisualTransition")]
	[Arguments("<Grid><Grid.RowDefinitions><RowDefinition>{0}</RowDefinition></Grid.RowDefinitions></Grid>", "RowDefinition")]
	[Arguments("<ContentControl><ContentControl.Template>{0}</ContentControl.Template></ContentControl>", "ContentControl.Template")]
	[Arguments("<ContentControl><ContentControl.Template><ControlTemplate>{0}</ControlTemplate></ContentControl.Template></ContentControl>", "ControlTemplate")]
	public void Text_in_markup_that_holds_only_elements_is_VYSARA025_where_it_is(string markup, string holder)
	{
		foreach (var text in new[] { "stray\n more", "<![CDATA[stray]]>" })
		{
			var diagnostic = Fails(string.Format(markup, $"\n  {text}\n"));
			diagnostic.Id.ShouldBe("VYSARA025");
			diagnostic.GetMessage().ShouldStartWith($"Text in <{holder}> is outside the XAML subset (");
			Line(diagnostic).ShouldBe(BodyLine + 1);
			var span = diagnostic.Location.SourceSpan;
			View(string.Format(markup, $"\n  {text}\n")).Substring(span.Start, span.Length).ShouldBe("stray");
		}
	}

	/// <summary>A text run starts at the tag before it, so it is reported where the source first says something: a line break
	/// written as an entity is no new line there.</summary>
	[Test]
	[Arguments("<Border>\n\n  stray</Border>", 2, "stray")]
	[Arguments("<StackPanel><Border />\n  stray\n  more</StackPanel>", 1, "stray")]
	[Arguments("<Border>\n&#10;&#10;stray</Border>", 1, "&#10;")]
	public void Text_in_an_element_is_warned_of_where_it_is(string body, int line, string at)
	{
		var xaml = View(body);
		var diagnostic = XamlGeneratorHarness.Run(xaml, CodeBehind).Diagnostics.ShouldHaveSingleItem();
		(diagnostic.Id, diagnostic.Severity).ShouldBe(("VYSARA013", DiagnosticSeverity.Warning));
		Line(diagnostic).ShouldBe(BodyLine + line);
		xaml.Substring(diagnostic.Location.SourceSpan.Start).ShouldStartWith(at);
	}

	/// <summary>Comments, design-time elements and what they hold are no text of the markup around them.</summary>
	[Test]
	public void Comments_and_design_time_content_among_elements_are_left_alone() =>
		Generates("""
			<StackPanel.Resources>
			  <!-- colours --> <d:Note>text</d:Note>
			  <ResourceDictionary d:Nope="1" xmlns:e="urn:e">
			    <!-- colours --> <d:Note>text</d:Note>
			    <Style TargetType="Border"> <!-- faint --> <d:Note>text</d:Note> <Setter Property="Opacity" Value="0.5"> <!-- half --> </Setter> </Style>
			  </ResourceDictionary>
			</StackPanel.Resources>
			<Grid><Grid.RowDefinitions> <!-- one --> <d:Note>text</d:Note> <RowDefinition d:Name="Top" /> </Grid.RowDefinitions></Grid>
			<ContentControl>
			  <VisualStateManager.VisualStateGroups>
			    <!-- one --> <d:Note>text</d:Note> <d:VisualStateGroup />
			    <VisualStateGroup x:Name="G"> <!-- one --> <d:Note>text</d:Note> <VisualState x:Name="A"> <!-- one --> <d:Note>text</d:Note> <Storyboard> <!-- none --> <d:Note>text</d:Note> </Storyboard> </VisualState> </VisualStateGroup>
			  </VisualStateManager.VisualStateGroups>
			</ContentControl>
			""");

	// --- A ResourceDictionary's attributes ---

	[Test]
	[Arguments("Nope=\"1\"", "VYSARA004", "'ResourceDictionary' has no settable property 'Nope'")]
	[Arguments("Grid.Row=\"1\"", "VYSARA004", "'ResourceDictionary' has no settable property 'Grid.Row'")]
	[Arguments("x:Load=\"False\"", "VYSARA025", "'x:Load' on <ResourceDictionary>")]
	[Arguments("Source=\"Colours.xaml\"", "VYSARA020", "a dictionary loaded from another file")]
	public void An_attribute_of_a_resource_dictionary_is_an_error_at_its_line(string attribute, string id, string message)
	{
		foreach (var markup in new[] { "<StackPanel.Resources><ResourceDictionary\n{0} /></StackPanel.Resources>", InAMergedDictionary.Replace("<ResourceDictionary>{0}", "<ResourceDictionary\n{0}>") })
		{
			var diagnostic = Fails(string.Format(markup, attribute));
			diagnostic.Id.ShouldBe(id);
			diagnostic.GetMessage().ShouldContain(message);
			Line(diagnostic).ShouldBe(BodyLine + 1);
		}
	}

	// --- Names and keys of what has none ---

	/// <summary>WinUI keeps a field for each named object, and takes a key anywhere and does nothing with it. The view shows the
	/// same without them, so it still builds, and code that uses such a name doesn't.</summary>
	[Test]
	[Arguments("<Grid><Grid.RowDefinitions><RowDefinition\n{0} Height=\"40\" /></Grid.RowDefinitions></Grid>", "RowDefinition")]
	[Arguments("<Grid><Grid.ColumnDefinitions><ColumnDefinition\n{0} /></Grid.ColumnDefinitions></Grid>", "ColumnDefinition")]
	[Arguments("<StackPanel.Resources><ResourceDictionary\n{0} /></StackPanel.Resources>", "ResourceDictionary")]
	[Arguments("<StackPanel.Resources><ResourceDictionary><ResourceDictionary.MergedDictionaries><ResourceDictionary\n{0} /></ResourceDictionary.MergedDictionaries></ResourceDictionary></StackPanel.Resources>", "ResourceDictionary")]
	[Arguments("<StackPanel.Resources><Style TargetType=\"Border\"><Setter\n{0} Property=\"Opacity\" Value=\"1\" /></Style></StackPanel.Resources>", "Setter")]
	[Arguments("<Border x:Name=\"Box\"><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualState x:Name=\"A\"><VisualState.Setters><Setter\n{0} Target=\"Box.Opacity\" Value=\"1\" /></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></Border>", "Setter")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualStateGroup.Transitions><VisualTransition\n{0} /></VisualStateGroup.Transitions></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>", "VisualTransition")]
	[Arguments("<ContentControl><ContentControl.Template><ControlTemplate\n{0}><Border /></ControlTemplate></ContentControl.Template></ContentControl>", "ControlTemplate")]
	[Arguments("<ItemsControl><ItemsControl.ItemTemplate><DataTemplate\n{0}><Border /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>", "DataTemplate")]
	public void An_x_Name_and_an_x_Key_on_markup_no_object_is_kept_for_are_warned_of_at_their_line(string markup, string on)
	{
		Warns(string.Format(markup, "x:Name=\"Named\""), $"Ignored x:Name 'Named' on {on}, so there is no field for it");
		Warns(string.Format(markup, "x:Name=\"Named\" x:FieldModifier=\"public\""), $"Ignored x:Name 'Named' on {on}, so there is no field for it");
		Warns(string.Format(markup, "x:Key=\"Keyed\""), $"Ignored x:Key 'Keyed' on {on}, so no {{StaticResource}} finds it");
	}

	[Test]
	[Arguments("<Border\nx:Key=\"Keyed\" />", "Border")]
	[Arguments("<Border><TextBlock\nx:Key=\"Keyed\" /></Border>", "TextBlock")]
	[Arguments("<Border><Border.Background><SolidColorBrush\nx:Key=\"Keyed\" Color=\"Red\" /></Border.Background></Border>", "SolidColorBrush")]
	[Arguments("<StackPanel.Resources><Style TargetType=\"Border\"><Setter Property=\"Background\"><Setter.Value><SolidColorBrush\nx:Key=\"Keyed\" Color=\"Red\" /></Setter.Value></Setter></Style></StackPanel.Resources>", "SolidColorBrush")]
	[Arguments("<StackPanel.Resources><ControlTemplate x:Key=\"T\"><Border\nx:Key=\"Keyed\" /></ControlTemplate></StackPanel.Resources>", "Border")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"\nx:Key=\"Keyed\" /></VisualStateManager.VisualStateGroups></ContentControl>", "VisualStateGroup")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualState x:Name=\"A\"\nx:Key=\"Keyed\" /></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>", "VisualState")]
	public void An_x_Key_on_what_is_no_resource_is_warned_of_at_its_line(string body, string on) =>
		Warns(body, $"Ignored x:Key 'Keyed' on {on}, so no {{StaticResource}} finds it");

	[Test]
	public void An_x_Key_on_the_root_is_warned_of()
	{
		var diagnostic = XamlGeneratorHarness.Run(View("").Replace("x:Class=", "x:Key=\"Keyed\" x:Class="), CodeBehind).Diagnostics.ShouldHaveSingleItem();
		(diagnostic.Id, diagnostic.Severity).ShouldBe(("VYSARA013", DiagnosticSeverity.Warning));
	}

	/// <summary>WinUI ignores an x:FieldModifier where there is no name to make a field of, on any markup.</summary>
	[Test]
	public void An_x_FieldModifier_with_no_x_Name_is_left_alone() =>
		Generates("""
			<StackPanel.Resources><ResourceDictionary x:FieldModifier="public"><Style TargetType="Border"><Setter x:FieldModifier="public" Property="Opacity" Value="1" /></Style></ResourceDictionary></StackPanel.Resources>
			<Grid><Grid.RowDefinitions><RowDefinition x:FieldModifier="public" /></Grid.RowDefinitions></Grid>
			<Border x:FieldModifier="public" />
			""");

	/// <summary>The brush has its key in the dictionary it is in, so all there is to say is that nothing takes the brush.</summary>
	[Test]
	public void What_a_dictionary_kept_as_a_resource_holds_is_VYSARA006_alone()
	{
		var diagnostic = Fails("<StackPanel.Resources><SolidColorBrush x:Key=\"A\" Color=\"Red\" /><ResourceDictionary x:Key=\"D\">\n<SolidColorBrush x:Key=\"B\" Color=\"Red\" /></ResourceDictionary></StackPanel.Resources>");
		diagnostic.Id.ShouldBe("VYSARA006");
		Line(diagnostic).ShouldBe(BodyLine + 1);
	}

	// Generate `body`, whose one diagnostic must be a warning on its second line, starting with `message`, and check that the
	// emitted code compiles.
	private static void Warns(string body, string message)
	{
		var xaml = View(body);
		var diagnostic = XamlGeneratorHarness.Run(xaml, CodeBehind).Diagnostics.ShouldHaveSingleItem();
		(diagnostic.Id, diagnostic.Severity).ShouldBe(("VYSARA013", DiagnosticSeverity.Warning));
		diagnostic.GetMessage().ShouldStartWith(message);
		Line(diagnostic).ShouldBe(BodyLine + 1);
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind).ShouldBeEmpty();
	}

	// --- One key for two resources, one property for two setters, one name for two states ---

	[Test]
	[Arguments("<StackPanel.Resources><SolidColorBrush x:Key=\"A\" Color=\"Red\" /><SolidColorBrush\nx:Key=\"A\" Color=\"Blue\" /></StackPanel.Resources>", "A second resource with the x:Key 'A'")]
	[Arguments("<StackPanel.Resources><SolidColorBrush x:Key=\"A\" Color=\"Red\" /><Style TargetType=\"Border\"\nx:Key=\"A\" /></StackPanel.Resources>", "A second resource with the x:Key 'A'")]
	[Arguments("<StackPanel.Resources><ResourceDictionary><ResourceDictionary.MergedDictionaries><ResourceDictionary><Style x:Key=\"A\" TargetType=\"Border\" /><ControlTemplate\nx:Key=\"A\"><Border /></ControlTemplate></ResourceDictionary></ResourceDictionary.MergedDictionaries></ResourceDictionary></StackPanel.Resources>", "A second resource with the x:Key 'A'")]
	[Arguments("<Border><Border.Resources><Style x:Key=\"A\" TargetType=\"Border\" /></Border.Resources><Border.Resources><Style\nx:Key=\"A\" TargetType=\"Border\" /></Border.Resources></Border>", "A second resource with the x:Key 'A'")]
	[Arguments("<StackPanel.Resources><Style TargetType=\"Border\" />\n<Style TargetType=\"Border\" /></StackPanel.Resources>", "A second Style for Border with no x:Key")]
	[Arguments("<StackPanel.Resources><Style TargetType=\"Border\" />\n<Style TargetType=\"BinaryVibrance.Vysara.Controls.Border\" /></StackPanel.Resources>", "A second Style for Border with no x:Key")]
	[Arguments("<StackPanel.Resources><Style TargetType=\"Border\"><Setter Property=\"Opacity\" Value=\"1\" /><Setter\nProperty=\"Opacity\" Value=\"0\" /></Style></StackPanel.Resources>", "Setting Opacity with two Setters of one Style")]
	[Arguments("<StackPanel.Resources><Style TargetType=\"Border\"><Setter Property=\"Opacity\" Value=\"1\" /><Setter\nProperty=\"UIElement.Opacity\"><Setter.Value>0</Setter.Value></Setter></Style></StackPanel.Resources>", "Setting UIElement.Opacity with two Setters of one Style")]
	[Arguments("<StackPanel.Resources><Style TargetType=\"Border\"><Setter Property=\"Canvas.Left\" Value=\"1\" /><Setter\nProperty=\"Canvas.Left\" Value=\"0\" /></Style></StackPanel.Resources>", "Setting Canvas.Left with two Setters of one Style")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualState x:Name=\"A\" /><VisualState\nx:Name=\"A\" /></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>", "A second VisualState named 'A'")]
	[Arguments("<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualState x:Name=\"A\" /></VisualStateGroup><VisualStateGroup x:Name=\"H\"><VisualState\nx:Name=\"A\" /></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>", "A second VisualState named 'A'")]
	public void What_would_replace_or_hide_another_of_its_name_is_VYSARA025_at_the_second(string body, string message)
	{
		var diagnostic = Fails(body);
		diagnostic.Id.ShouldBe("VYSARA025");
		diagnostic.GetMessage().ShouldStartWith(message);
		Line(diagnostic).ShouldBe(BodyLine + 1);
	}

	/// <summary>WinUI keys a style by its x:Name, which is an error of its own here, so neither it nor the style after it is a
	/// second style with no key.</summary>
	[Test]
	[Arguments("<Style TargetType=\"Border\" />")]
	[Arguments("<Style TargetType=\"Border\" /><Style x:Key=\"B\" TargetType=\"Border\" />")]
	public void A_style_with_an_x_Name_is_no_second_style_with_no_key(string others)
	{
		foreach (var body in new[] { "<Style x:Name=\"A\" TargetType=\"Border\" />" + others, others + "<Style x:Name=\"A\" TargetType=\"Border\" />" })
			Fails($"<StackPanel.Resources>{body}</StackPanel.Resources>").GetMessage().ShouldStartWith("'x:Name' on <Style>");
	}

	/// <summary>A dictionary overrides those merged into it and those above it, a style's setter its base's, and each control has
	/// states of its own.</summary>
	[Test]
	public void The_same_key_property_or_state_in_two_places_is_no_mistake()
	{
		const string resources = "<SolidColorBrush x:Key=\"A\" x:Name=\"Ink{0}\" Color=\"Red\" /><Style TargetType=\"Border\" /><Style TargetType=\"Button\" /><ControlTemplate x:Key=\"Border\"><Border /></ControlTemplate>";
		const string states = "<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"G\"><VisualState x:Name=\"A\" /><VisualState x:Name=\"a\" /><VisualState /><VisualState /></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>";
		Generates($$"""
			<StackPanel.Resources><ResourceDictionary>
			  <ResourceDictionary.MergedDictionaries><ResourceDictionary>{{string.Format(resources, 1)}}</ResourceDictionary><ResourceDictionary>{{string.Format(resources, 2)}}</ResourceDictionary></ResourceDictionary.MergedDictionaries>
			  {{string.Format(resources, 3)}}
			</ResourceDictionary></StackPanel.Resources>
			<Border><Border.Resources>{{string.Format(resources, 4)}}</Border.Resources></Border>
			<Border><Border.Resources>{{string.Format(resources, 5)}}
			  <Style x:Key="Base" TargetType="Border"><Setter Property="Opacity" Value="1" /><Setter Property="Width" Value="1" /></Style>
			  <Style x:Key="Derived" TargetType="Border" BasedOn="{StaticResource Base}"><Setter Property="Opacity" Value="0" /></Style>
			</Border.Resources></Border>
			{{states}}{{states}}
			""");
	}
}
