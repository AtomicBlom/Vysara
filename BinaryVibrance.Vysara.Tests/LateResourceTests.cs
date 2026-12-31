using Microsoft.CodeAnalysis;

using BinaryVibrance.Vysara.Media;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// A {StaticResource} finds a key that C# has put in the Resources of the view, of an application's own control, or of an
/// element that an application's attached property is set on. One whose key an element around it writes, but only after it, is
/// VYSARA033 where nothing it looks in can hold the key, and VYSARA034, a warning, where C# may have put it there. Each view
/// here is built and run as well, with C# that supplies the key and without, so the reports are held to what the generated
/// lookup finds.
/// </summary>
public sealed class LateResourceTests
{
	private const string Ink = """<SolidColorBrush x:Key="Ink" Color="#33CC66" />""";
	private const string Other = """<SolidColorBrush x:Key="Other" Color="Blue" />""";
	private const string Base = """<Style x:Key="Base" TargetType="Border" />""";
	private const string Derived = """<Style x:Key="Derived" TargetType="Border" BasedOn="{StaticResource Base}" />""";
	private const string Themed = """<Style x:Key="Themed" TargetType="Grid"><Setter Property="local:Palette.Theme" Value="Dark" /></Style>""";
	private const string InkRow = """<ItemsControl.ItemTemplate><DataTemplate><Border Background="{StaticResource Ink}" /></DataTemplate></ItemsControl.ItemTemplate>""";
	private const string RowInk = "((Border)List.ItemTemplate!.Factory(null)).Background";
	private const string NestedRowInk = "((Border)((ItemsControl)List.ItemTemplate!.Factory(null)).ItemTemplate!.Factory(null)).Background";

	// A root of a type that isn't sealed, which the view derives from, so its constructor can fill its Resources first; and one
	// of a sealed type, which the view makes as it is built.
	private const string Derivable = "ContentControl";
	private const string Sealed = "StackPanel";
	// A view whose code-behind names no base, which is all the generator sees of it.
	private const string BaseUnseen = "local:Gate";
	private const string UnseenHalf = "namespace Demo { partial class Gate : BinaryVibrance.Vysara.Controls.ContentControl { } }";

	// Build and run a view whose root is a `root` holding `body`, where <Root.Resources> is the root's, and evaluate `found`,
	// the C# expression for what its {StaticResource} found. With fromCode, the view's constructor puts an Ink and a Base in
	// the view's Resources before InitializeComponent, where the view is an element itself, a Card's, a Mine's and a Gate's put
	// them in their own, and setting Palette.Theme on an element puts them in the element's.
	private static (Diagnostic[] Reported, object? Found) Run(string body, string found, bool fromCode, string root = Derivable)
	{
		var (xaml, codeBehind) = View(body, found, fromCode, root);
		var view = XamlGeneratorHarness.Load(xaml, codeBehind, UnseenHalf).GetType("Demo.V")!;
		return ([.. XamlGeneratorHarness.Run(xaml, codeBehind).Diagnostics], view.GetProperty("Found")!.GetValue(Activator.CreateInstance(view)));
	}

	// What the same view reports, for one that can't be built.
	private static Diagnostic[] Reported(string body, string root)
	{
		var (xaml, codeBehind) = View(body, "null", fromCode: false, root);
		return [.. XamlGeneratorHarness.Run(xaml, codeBehind).Diagnostics];
	}

	private static (string Xaml, string CodeBehind) View(string body, string found, bool fromCode, string root)
	{
		body = body.Replace("Root.Resources>", root + ".Resources>");
		var xaml = $$"""
			<{{root}} xmlns="https://github.com/AtomicBlom/Vysara/ui"
			          xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			          xmlns:vysara="https://github.com/AtomicBlom/Vysara/extensions"
			          xmlns:local="using:Demo"
			          xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
			          xmlns:d="http://schemas.microsoft.com/expression/blend/2008"
			          mc:Ignorable="d"
			          x:Class="Demo.V">
			  {{body}}
			</{{root}}>
			""";
		var codeBehind = $$"""
			#nullable enable
			using BinaryVibrance.Vysara;
			using BinaryVibrance.Vysara.Animation;
			using BinaryVibrance.Vysara.Controls;
			using BinaryVibrance.Vysara.Extensions;
			using BinaryVibrance.Vysara.Media;
			namespace Demo
			{
				public partial class V
				{
					public V()
					{
						Supply(this);
						InitializeComponent();
					}
					public string Theme => "Dark";
					public object? Found => {{found}};
					public static void Supply(object view)
					{
						if (!{{(fromCode ? "true" : "false")}} || view is not FrameworkElement element)
							return;
						element.Resources = new ResourceDictionary();
						element.Resources.Add("Ink", new SolidColorBrush(HdrColor.FromRgb(255, 0, 0)));
						element.Resources.Add("Base", new Style { TargetType = typeof(Border) });
					}
				}
				public class Card : ContentControl { public Card() => V.Supply(this); }
				public class Mine : ContentControl { public Mine() => V.Supply(this); public new int FindResource(string ore) => 0; }
				public partial class Gate { public Gate() => V.Supply(this); public UIElement? Inner { get; set; } public Brush? Paint { get; set; } }
				public static class Mark { public static object? Last; public static void SetTint(DependencyObject on, object? value) => Last = value; }
				public class Row { public string Theme => "Dark"; }
				public static class Palette
				{
					public static readonly DependencyProperty<FrameworkElement, string?> ThemeProperty = DependencyProperty.RegisterAttached("Theme",
						new PropertyMetadata<FrameworkElement, string?> { PropertyChanged = static (element, _, _) => V.Supply(element) });
					public static void SetTheme(FrameworkElement element, string? value) => element.SetValue(ThemeProperty, value);
				}
			}
			""";
		return (xaml, codeBehind);
	}

	public static IEnumerable<(string Form, string Body, string Found)> WrittenOnlyLater() =>
	[
		("on an element above it", $$"""<Border x:Name="Box" Background="{StaticResource Ink}" /><Root.Resources>{{Ink}}</Root.Resources>""", "Box.Background"),
		("on the element itself", $$"""<Grid x:Name="Box" Background="{StaticResource Ink}"><Grid.Resources>{{Ink}}</Grid.Resources></Grid>""", "Box.Background"),
		("later in its own dictionary", $$"""<Grid x:Name="Box"><Grid.Resources>{{Derived}}{{Base}}</Grid.Resources></Grid>""", "((Style)Box.Resources![\"Derived\"]!).BasedOn"),
		("later in a merged dictionary", $$"""<Grid x:Name="Box"><Grid.Resources><ResourceDictionary>{{Derived}}<ResourceDictionary.MergedDictionaries><ResourceDictionary>{{Base}}</ResourceDictionary></ResourceDictionary.MergedDictionaries></ResourceDictionary></Grid.Resources></Grid>""", "((Style)Box.Resources![\"Derived\"]!).BasedOn"),
		("from a style's setter", $$"""<Grid x:Name="Box"><Grid.Resources><Style x:Key="S" TargetType="Border"><Setter Property="Background" Value="{StaticResource Ink}" /></Style>{{Ink}}</Grid.Resources></Grid>""", "((Style)Box.Resources![\"S\"]!).Setters[0].Value"),
		("from an attached property", $$"""<TextBlock x:Name="Line" vysara:TextEffects.OutlineBrush="{StaticResource Ink}" /><Root.Resources>{{Ink}}</Root.Resources>""", "TextEffects.GetOutlineBrush(Line)"),
		("before an application's attached property is set", $$"""<Grid x:Name="Box" Background="{StaticResource Ink}" local:Palette.Theme="Dark"><Grid.Resources>{{Ink}}</Grid.Resources></Grid>""", "Box.Background"),
		("where a binding sets an application's attached property, which the view reads once it is built", $$"""<Grid x:Name="Box" local:Palette.Theme="{x:Bind Theme}" Background="{StaticResource Ink}"><Grid.Resources>{{Ink}}</Grid.Resources></Grid>""", "Box.Background"),
		("from an object that is no element", $$"""<TextBlock x:Name="Line"><TextBlock.TextHighlighters><TextHighlighter Foreground="{StaticResource Ink}" /></TextBlock.TextHighlighters><TextBlock.Resources>{{Ink}}</TextBlock.Resources></TextBlock>""", "Line.TextHighlighters[0].Foreground"),
		("from a visual state", $$"""<ContentControl x:Name="Host"><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><VisualState.Setters><Setter Target="Host.Background" Value="{StaticResource Ink}" /></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl><Root.Resources>{{Ink}}</Root.Resources>""", "VisualStateManager.GetVisualStateGroups(Host)[0].States[0].Setters[0].Value"),
		("from a row, on its items control", $$"""<ItemsControl x:Name="List">{{InkRow}}<ItemsControl.Resources>{{Ink}}</ItemsControl.Resources></ItemsControl>""", RowInk),
		("from a row, above its items control", $$"""<ItemsControl x:Name="List">{{InkRow}}</ItemsControl><Root.Resources>{{Ink}}</Root.Resources>""", RowInk),
		("from a row, inside the row", $$"""<ItemsControl x:Name="List"><ItemsControl.ItemTemplate><DataTemplate><Grid Background="{StaticResource Ink}"><Grid.Resources>{{Ink}}</Grid.Resources></Grid></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""", "((Grid)List.ItemTemplate!.Factory(null)).Background"),
		("from an items panel", $$"""<ItemsControl x:Name="List"><ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Background="{StaticResource Ink}" /></ItemsPanelTemplate></ItemsControl.ItemsPanel></ItemsControl><Root.Resources>{{Ink}}</Root.Resources>""", "List.ItemsPanel!.Factory().Background"),
	];

	/// <summary>An error is for a lookup that finds nothing whatever the application's C# does: a view whose root is of a sealed
	/// type isn't an element, so its code-behind can put nothing in the root's resources before the root is built.</summary>
	[Test]
	[MethodDataSource(nameof(WrittenOnlyLater))]
	[Arguments("later in the root's own dictionary", "<Root.Resources>" + Derived + Base + "</Root.Resources>", "((Style)Root.Resources![\"Derived\"]!).BasedOn")]
	[Arguments("by the resource that names it", """<Grid x:Name="Box"><Grid.Resources><Style x:Key="Base" TargetType="Border" BasedOn="{StaticResource Base}" /></Grid.Resources></Grid>""", "((Style)Box.Resources![\"Base\"]!).BasedOn")]
	public void A_key_nothing_it_looks_in_can_hold_is_VYSARA033(string form, string body, string found)
	{
		foreach (var fromCode in new[] { false, true })
		{
			var (reported, value) = Run(body, found, fromCode, Sealed);
			value.ShouldBeNull(form);
			var error = reported.ShouldHaveSingleItem();
			error.Id.ShouldBe("VYSARA033", form);
			error.Severity.ShouldBe(DiagnosticSeverity.Error, form);
		}
	}

	public static IEnumerable<(string Form, string Root, string Body, string Found)> FoundOnlyFromCode() =>
	[
		.. WrittenOnlyLater().Select(static late => (late.Form, Derivable, late.Body, late.Found)),
		("the view has resources, and an element inside it writes the key later", Derivable, $$"""<Root.Resources>{{Other}}</Root.Resources><Grid><Border x:Name="Box" Background="{StaticResource Ink}" /><Grid.Resources>{{Ink}}</Grid.Resources></Grid>""", "Box.Background"),
		("later in the view's own dictionary", Derivable, $$"""<Root.Resources>{{Derived}}{{Base}}</Root.Resources>""", "((Style)Resources![\"Derived\"]!).BasedOn"),
		("from a row, below the view's resources", Derivable, $$"""<Root.Resources>{{Other}}</Root.Resources><ItemsControl x:Name="List">{{InkRow}}<ItemsControl.Resources>{{Ink}}</ItemsControl.Resources></ItemsControl>""", RowInk),
		("on an application's own control", Sealed, $$"""<local:Card x:Name="Own" Background="{StaticResource Ink}" /><Root.Resources>{{Ink}}</Root.Resources>""", "Own.Background"),
		("inside an application's own control", Sealed, $$"""<Grid><local:Card><Border x:Name="Box" Background="{StaticResource Ink}" /></local:Card><Grid.Resources>{{Ink}}</Grid.Resources></Grid>""", "Box.Background"),
		("inside an application's own control with resources", Sealed, $$"""<Grid><local:Card><local:Card.Resources>{{Other}}</local:Card.Resources><Border x:Name="Box" Background="{StaticResource Ink}" /></local:Card><Grid.Resources>{{Ink}}</Grid.Resources></Grid>""", "Box.Background"),
		("on an element an application's attached property is set on", Sealed, $$"""<Grid x:Name="Box" local:Palette.Theme="Dark" Background="{StaticResource Ink}"><Grid.Resources>{{Ink}}</Grid.Resources></Grid>""", "Box.Background"),
		("the same, as a property element", Sealed, $$"""<Grid x:Name="Box"><local:Palette.Theme>Dark</local:Palette.Theme><Grid.Resources>{{Derived}}{{Base}}</Grid.Resources></Grid>""", "((Style)Box.Resources![\"Derived\"]!).BasedOn"),
		("the same, by a binding in a row, which reads it as the row is built", Sealed, $$"""<ItemsControl x:Name="List"><ItemsControl.ItemTemplate><DataTemplate x:DataType="local:Row"><Grid local:Palette.Theme="{x:Bind Theme}" Background="{StaticResource Ink}"><Grid.Resources>{{Ink}}</Grid.Resources></Grid></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""", "((Grid)List.ItemTemplate!.Factory(new Row())).Background"),
		("inside an element an application's attached property is set on", Sealed, $$"""<Grid local:Palette.Theme="Dark"><StackPanel><Border x:Name="Box" Background="{StaticResource Ink}" /><StackPanel.Resources>{{Ink}}</StackPanel.Resources></StackPanel></Grid>""", "Box.Background"),
		("the same, with resources", Sealed, $$"""<Grid local:Palette.Theme="Dark"><Grid.Resources>{{Other}}</Grid.Resources><StackPanel><Border x:Name="Box" Background="{StaticResource Ink}" /><StackPanel.Resources>{{Ink}}</StackPanel.Resources></StackPanel></Grid>""", "Box.Background"),
		("on an element whose style sets an application's attached property", Sealed, $$"""<StackPanel><StackPanel.Resources>{{Themed}}</StackPanel.Resources><Grid x:Name="Box" Style="{StaticResource Themed}" Background="{StaticResource Ink}"><Grid.Resources>{{Ink}}</Grid.Resources></Grid></StackPanel>""", "Box.Background"),
		("inside a view whose code-behind names no base", Sealed, $$"""<ContentControl><local:Gate x:Name="Own"><local:Gate.Inner><Border Background="{StaticResource Ink}" /></local:Gate.Inner></local:Gate><ContentControl.Resources>{{Ink}}</ContentControl.Resources></ContentControl>""", "((Border)Own.Inner!).Background"),
		("from a row, on an application's own control around it", Sealed, $$"""<local:Card><ItemsControl x:Name="List">{{InkRow}}</ItemsControl><local:Card.Resources>{{Ink}}</local:Card.Resources></local:Card>""", RowInk),
	];

	/// <summary>
	/// Where what is asked may have been filled by the application's C# — the view, a control of the application's own, or
	/// an element that its attached property is set on — the key may be there, and a view that works must go on building.
	/// </summary>
	[Test]
	[MethodDataSource(nameof(FoundOnlyFromCode))]
	public void A_key_only_CSharp_can_have_supplied_is_VYSARA034(string form, string root, string body, string found)
	{
		foreach (var fromCode in new[] { false, true })
		{
			var (reported, value) = Run(body, found, fromCode, root);
			(value is not null).ShouldBe(fromCode, form);
			var warning = reported.ShouldHaveSingleItem();
			warning.Id.ShouldBe("VYSARA034", form);
			warning.Severity.ShouldBe(DiagnosticSeverity.Warning, form);
		}
	}

	public static IEnumerable<(string Form, string Root, string Body, string Found)> WrittenByNothing() =>
	[
		("on the view", Derivable, """<Grid><Border x:Name="Box" Background="{StaticResource Ink}" /></Grid>""", "Box.Background"),
		("on the view, from an object that is no element", Derivable, """<TextBlock x:Name="Line"><TextBlock.TextHighlighters><TextHighlighter Foreground="{StaticResource Ink}" /></TextBlock.TextHighlighters></TextBlock>""", "Line.TextHighlighters[0].Foreground"),
		("on the view, from a visual state", Derivable, """<ContentControl x:Name="Host"><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><VisualState.Setters><Setter Target="Host.Background" Value="{StaticResource Ink}" /></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VisualStateManager.GetVisualStateGroups(Host)[0].States[0].Setters[0].Value"),
		("on the view, by a style", Derivable, $$"""<Grid x:Name="Box"><Grid.Resources>{{Derived}}</Grid.Resources></Grid>""", "((Style)Box.Resources![\"Derived\"]!).BasedOn"),
		("on the view, by a style with the same key", Derivable, """<Grid x:Name="Box"><Grid.Resources><Style x:Key="Base" TargetType="Border" BasedOn="{StaticResource Base}" /></Grid.Resources></Grid>""", "((Style)Box.Resources![\"Base\"]!).BasedOn"),
		("on the view, by a style with the same key in the view's dictionary", Derivable, """<Root.Resources><Style x:Key="Base" TargetType="Border" BasedOn="{StaticResource Base}" /></Root.Resources>""", "((Style)Resources![\"Base\"]!).BasedOn"),
		("on the view, from a row", Derivable, $$"""<ItemsControl x:Name="List">{{InkRow}}</ItemsControl>""", RowInk),
		("on the view, from a row in a row", Derivable, $$"""<ItemsControl x:Name="List"><ItemsControl.ItemTemplate><DataTemplate><ItemsControl>{{InkRow}}</ItemsControl></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""", NestedRowInk),
		("on the view, from an items panel", Derivable, """<ItemsControl x:Name="List"><ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Background="{StaticResource Ink}" /></ItemsPanelTemplate></ItemsControl.ItemsPanel></ItemsControl>""", "List.ItemsPanel!.Factory().Background"),
		("on an application's own control around it", Sealed, """<local:Card><Grid><Border x:Name="Box" Background="{StaticResource Ink}" /></Grid></local:Card>""", "Box.Background"),
		("on an application's own control, from a row", Sealed, $$"""<local:Card><ItemsControl x:Name="List">{{InkRow}}</ItemsControl></local:Card>""", RowInk),
		("on an application's own control, from an items panel", Sealed, """<local:Card><ItemsControl x:Name="List"><ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Background="{StaticResource Ink}" /></ItemsPanelTemplate></ItemsControl.ItemsPanel></ItemsControl></local:Card>""", "List.ItemsPanel!.Factory().Background"),
		("on an application's own control in a row", Sealed, """<ItemsControl x:Name="List"><ItemsControl.ItemTemplate><DataTemplate><local:Card><Border Background="{StaticResource Ink}" /></local:Card></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""", "((Border)((Card)List.ItemTemplate!.Factory(null)).Content!).Background"),
		("on an application's own control in a row, from a row in it", Sealed, $$"""<ItemsControl x:Name="List"><ItemsControl.ItemTemplate><DataTemplate><local:Card><ItemsControl>{{InkRow}}</ItemsControl></local:Card></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""", "((Border)((ItemsControl)((Card)List.ItemTemplate!.Factory(null)).Content!).ItemTemplate!.Factory(null)).Background"),
		("on an element an application's attached property is set on, around it", Sealed, """<Grid local:Palette.Theme="Dark"><StackPanel><Border x:Name="Box" Background="{StaticResource Ink}" /></StackPanel></Grid>""", "Box.Background"),
		("on an element an application's attached property is set on, by a style with the same key", Sealed, """<Grid x:Name="Box" local:Palette.Theme="Dark"><Grid.Resources><Style x:Key="Base" TargetType="Border" BasedOn="{StaticResource Base}" /></Grid.Resources></Grid>""", "((Style)Box.Resources![\"Base\"]!).BasedOn"),
		("on an element an application's attached property is set on, from a row", Sealed, $$"""<Grid local:Palette.Theme="Dark"><ItemsControl x:Name="List">{{InkRow}}</ItemsControl></Grid>""", RowInk),
		("on an application's own control with another FindResource, around it, in a view that is asked too", Derivable, """<local:Mine><Border x:Name="Box" Background="{StaticResource Ink}" /></local:Mine>""", "Box.Background"),
		("on an application's own control with another FindResource, itself", Sealed, """<local:Mine x:Name="Box" Background="{StaticResource Ink}" />""", "Box.Background"),
		("on a view whose code-behind names no base, itself", Sealed, """<ContentControl><local:Gate x:Name="Own" Paint="{StaticResource Ink}" /></ContentControl>""", "Own.Paint"),
		("on a view whose code-behind names no base, around it", Sealed, """<ContentControl><local:Gate x:Name="Own"><local:Gate.Inner><Border Background="{StaticResource Ink}" /></local:Gate.Inner></local:Gate></ContentControl>""", "((Border)Own.Inner!).Background"),
		("on a view whose code-behind names no base, from a row", Sealed, $$"""<ContentControl><local:Gate><local:Gate.Inner><ItemsControl x:Name="List">{{InkRow}}</ItemsControl></local:Gate.Inner></local:Gate></ContentControl>""", RowInk),
		("on the view, whose root is one", BaseUnseen, """<local:Gate.Inner><Border Background="{StaticResource Ink}" /></local:Gate.Inner>""", "((Border)Inner!).Background"),
		("on the view, whose root is one, from a row", BaseUnseen, $$"""<local:Gate.Inner><ItemsControl x:Name="List">{{InkRow}}</ItemsControl></local:Gate.Inner>""", RowInk),
		("on the view, for an attached property of an object that is no element", Derivable, """<Border><Border.Background><SolidColorBrush local:Mark.Tint="{StaticResource Ink}" /></Border.Background></Border>""", "Mark.Last"),
		("on an application's own control in a control's template", Sealed, """<ContentControl x:Name="Host"><ContentControl.Template><ControlTemplate><local:Card><Border Background="{StaticResource Ink}" /></local:Card></ControlTemplate></ContentControl.Template></ContentControl>""", "((Border)((Card)Host.Template!.Factory(Host)).Content!).Background"),
	];

	/// <summary>C# may fill a view's Resources before InitializeComponent, an application's own control's in its constructor,
	/// and any element's as an attached property is set on it, whether or not the markup writes them any, and a
	/// {StaticResource} finds what they hold, as in WinUI.</summary>
	[Test]
	[MethodDataSource(nameof(WrittenByNothing))]
	public void A_key_only_CSharp_supplies_is_found_and_not_reported(string form, string root, string body, string found)
	{
		foreach (var fromCode in new[] { false, true })
		{
			var (reported, value) = Run(body, found, fromCode, root);
			(value is not null).ShouldBe(fromCode, form);
			reported.ShouldBeEmpty(form);
		}
	}

	/// <summary>WinUI finds nothing in an element that a style gave it, by a setter for an application's attached property.</summary>
	[Test]
	[Arguments("""<Border x:Name="Box" Background="{StaticResource Ink}" />""", "Box.Background")]
	[Arguments("""<ItemsControl x:Name="List">""" + InkRow + "</ItemsControl>", RowInk)]
	public void A_key_a_style_gives_an_element_around_it_is_not_found(string body, string found)
	{
		var (reported, value) = Run($$"""<Root.Resources>{{Themed}}</Root.Resources><Grid Style="{StaticResource Themed}">{{body}}</Grid>""", found, fromCode: true, Sealed);
		value.ShouldBeNull();
		reported.ShouldBeEmpty();
	}

	/// <summary>An application's own control is nearer than the view around it, so its key is the one taken, as in WinUI.</summary>
	[Test]
	[Arguments("""<Border x:Name="Box" Background="{StaticResource Ink}" />""", "Box.Background")]
	[Arguments("""<ItemsControl x:Name="List">""" + InkRow + "</ItemsControl>", RowInk)]
	public void The_key_an_applications_own_control_supplies_is_taken_before_the_views(string body, string found)
	{
		var inside = $"<Root.Resources>{Ink}</Root.Resources><local:Card>{body}</local:Card>";
		((SolidColorBrush)Run(inside, found, fromCode: false).Found!).Color.ShouldBe(HdrColor.FromRgb(0x33, 0xCC, 0x66));
		((SolidColorBrush)Run(inside, found, fromCode: true).Found!).Color.ShouldBe(HdrColor.FromRgb(255, 0, 0));
	}

	/// <summary>A style can't be BasedOn one for another type (VYSARA012), but one further out than an application's own control
	/// may not be the one it finds: the control's C# may have given it one that fits. What the markup writes on the control is
	/// what is found there.</summary>
	[Test]
	public void A_base_for_another_type_is_not_reported_where_CSharp_may_have_supplied_a_nearer_one()
	{
		const string unfit = """<Style x:Key="Base" TargetType="TextBlock" />""";
		const string found = "((Style?)((Style)Box.Resources![\"Derived\"]!).BasedOn)?.TargetType?.Name";
		var box = $"""<Grid x:Name="Box"><Grid.Resources>{Derived}</Grid.Resources></Grid>""";

		var (reported, value) = Run($"<Root.Resources>{unfit}</Root.Resources><local:Card>{box}</local:Card>", found, fromCode: true, Sealed);
		value.ShouldBe("Border");
		reported.ShouldBeEmpty();

		Reported($"<Root.Resources>{unfit}</Root.Resources><ContentControl>{box}</ContentControl>", Sealed)
			.ShouldHaveSingleItem().Id.ShouldBe("VYSARA012");
		Reported($"<local:Card><local:Card.Resources>{unfit}</local:Card.Resources>{box}</local:Card>", Sealed)
			.ShouldHaveSingleItem().Id.ShouldBe("VYSARA012");
	}

	/// <summary>The view's dictionary holds what its C# gave it before what the markup merges into it, so a style merged there
	/// may not be the base that is found either. In a dictionary C# can't have given anything, it is.</summary>
	[Test]
	public void A_merged_base_for_another_type_is_not_reported_where_CSharp_may_have_supplied_one_that_comes_first()
	{
		const string merged = """<Root.Resources><ResourceDictionary><ResourceDictionary.MergedDictionaries><ResourceDictionary><Style x:Key="Base" TargetType="TextBlock" /></ResourceDictionary></ResourceDictionary.MergedDictionaries></ResourceDictionary></Root.Resources>""";
		const string box = $"""<Grid x:Name="Box"><Grid.Resources>{Derived}</Grid.Resources></Grid>""";

		var (reported, value) = Run(merged + box, "((Style)Box.Resources![\"Derived\"]!).BasedOn?.TargetType?.Name", fromCode: true);
		value.ShouldBe("Border");
		reported.ShouldBeEmpty();

		Reported(merged + box, Sealed).ShouldHaveSingleItem().Id.ShouldBe("VYSARA012");
	}

	/// <summary>Hot reload builds a view again where it is shown. What it finds then is what it will find when the application
	/// starts again and the view is built before it is shown: its own resources, and not those of what it is shown in.</summary>
	[Test]
	[Arguments("")]
	[Arguments("<Root.Resources>" + Other + "</Root.Resources>")]
	public void A_view_built_again_in_a_tree_finds_nothing_in_what_is_above_it(string resources)
	{
		var body = $$"""{{resources}}<StackPanel><Border x:Name="Box" Background="{StaticResource Ink}" /><ItemsControl x:Name="List">{{InkRow}}</ItemsControl></StackPanel>""";
		const string found = $"new object?[] {{ Box.Background, {RowInk} }}";
		foreach (var fromCode in new[] { false, true })
		{
			var (xaml, codeBehind) = View(body, found, fromCode, Derivable);
			var type = XamlGeneratorHarness.Load(xaml, codeBehind, UnseenHalf).GetType("Demo.V")!;
			var view = (BinaryVibrance.Vysara.Controls.ContentControl)Activator.CreateInstance(type)!;
			var first = (object?[])type.GetProperty("Found")!.GetValue(view)!;
			first.ShouldAllBe(brush => brush != null == fromCode);

			var page = new BinaryVibrance.Vysara.Controls.Border { Resources = new ResourceDictionary(), Child = view };
			page.Resources.Add("Ink", new SolidColorBrush(HdrColor.FromRgb(0, 0, 255)));
			type.GetMethod("RebuildComponent")!.Invoke(view, null);

			((object?[])type.GetProperty("Found")!.GetValue(view)!).ShouldBe(first);
		}
	}

	/// <summary>A template's factory has names of its own for what it is given, which nothing in the template can take.</summary>
	[Test]
	[Arguments("__resources")]
	[Arguments("__page")]
	[Arguments("__item")]
	public void An_element_in_a_template_named_as_what_its_factory_takes_is_VYSARA011(string name) =>
		Reported($"""<ItemsControl><ItemsControl.ItemTemplate><DataTemplate><Border x:Name="{name}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""", Derivable)
			.ShouldHaveSingleItem().Id.ShouldBe("VYSARA011");

	/// <summary>An application's own control may have a Resources of its own that is no dictionary (a game's stock of ore),
	/// which isn't what a {StaticResource} asks.</summary>
	[Test]
	public void An_applications_own_control_may_name_something_else_Resources() =>
		XamlGeneratorHarness.CompileErrors($"""
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            xmlns:local="using:Demo"
			            x:Class="Demo.V">
				<local:Mine><ItemsControl>{InkRow}</ItemsControl></local:Mine>
			</StackPanel>
			""", """
			namespace Demo
			{
				public partial class V { }
				public class Mine : BinaryVibrance.Vysara.Controls.ContentControl { public new int Resources { get; set; } }
			}
			""").ShouldBeEmpty();

	public static IEnumerable<(string Form, string Body, string Found)> Found() =>
	[
		("above it, with a nearer one written after it", $$"""<ContentControl.Resources>{{Ink}}</ContentControl.Resources><Grid><Border x:Name="Box" Background="{StaticResource Ink}" /><Grid.Resources>{{Ink}}</Grid.Resources></Grid>""", "Box.Background"),
		("above it, by a resource with the same key", $$"""<ContentControl.Resources>{{Base}}</ContentControl.Resources><Grid x:Name="Box"><Grid.Resources><Style x:Key="Base" TargetType="Border" BasedOn="{StaticResource Base}" /></Grid.Resources></Grid>""", "((Style)Box.Resources![\"Base\"]!).BasedOn"),
		("on the element whose visual states name it, which are built last", $$"""<ContentControl x:Name="Host"><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><VisualState.Setters><Setter Target="Host.Background" Value="{StaticResource Ink}" /></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups><ContentControl.Resources>{{Ink}}</ContentControl.Resources></ContentControl>""", "VisualStateManager.GetVisualStateGroups(Host)[0].States[0].Setters[0].Value"),
		("later in the dictionary that holds the template, by the time a row is built", $$"""<ContentControl.Resources><ItemsControl x:Key="List">{{InkRow}}</ItemsControl>{{Ink}}</ContentControl.Resources>""", "((Border)((ItemsControl)Resources![\"List\"]!).ItemTemplate!.Factory(null)).Background"),
	];

	/// <summary>What the lookup finds in the markup alone isn't reported, wherever else the key is written.</summary>
	[Test]
	[MethodDataSource(nameof(Found))]
	public void A_key_that_is_found_is_not_reported(string form, string body, string found)
	{
		var (reported, value) = Run(body, found, fromCode: false);
		value.ShouldNotBeNull(form);
		reported.ShouldBeEmpty(form);
	}

	/// <summary>A key no element around it writes may be meant to come from C#, wherever else it is written, design-time markup
	/// included; a ControlTemplate finds its keys from the control it is applied to; and when a template in a dictionary builds
	/// isn't known here, so one that builds before a later key is in the dictionary isn't reported either.</summary>
	[Test]
	[Arguments("""<StackPanel><Grid><Grid.Resources><SolidColorBrush x:Key="Ink" Color="Red" /></Grid.Resources></Grid><Border Background="{StaticResource Ink}" /></StackPanel>""")]
	[Arguments("""<StackPanel><Border Background="{StaticResource Ink}" /><Grid><Grid.Resources><SolidColorBrush x:Key="Ink" Color="Red" /></Grid.Resources></Grid></StackPanel>""")]
	[Arguments("""<ContentControl><ContentControl.Template><ControlTemplate><Border Background="{StaticResource Ink}" /></ControlTemplate></ContentControl.Template><ContentControl.Resources><SolidColorBrush x:Key="Ink" Color="Red" /></ContentControl.Resources></ContentControl>""")]
	[Arguments("""<ContentControl><ContentControl.Template><ControlTemplate><ItemsControl><ItemsControl.ItemTemplate><DataTemplate><Border Background="{StaticResource Ink}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl></ControlTemplate></ContentControl.Template><ContentControl.Resources><SolidColorBrush x:Key="Ink" Color="Red" /></ContentControl.Resources></ContentControl>""")]
	[Arguments("""<Grid><Border Background="{StaticResource Ink}" /><d:Grid.Resources><SolidColorBrush x:Key="Ink" Color="Red" /></d:Grid.Resources></Grid>""")]
	[Arguments("""<Grid><Grid.Resources><ContentPresenter x:Key="Shown" Content="x"><ContentPresenter.ContentTemplate><DataTemplate><Border Background="{StaticResource Ink}" /></DataTemplate></ContentPresenter.ContentTemplate></ContentPresenter><SolidColorBrush x:Key="Ink" Color="Red" /></Grid.Resources></Grid>""")]
	public void A_key_the_markup_says_nothing_of_is_not_reported(string body)
	{
		Run(body, "null", fromCode: false).Reported.ShouldBeEmpty();
		Run(body, "null", fromCode: false, Sealed).Reported.ShouldBeEmpty();
	}

	/// <summary>The report is at the {StaticResource}, and says where the resource is.</summary>
	[Test]
	public void The_report_is_at_the_line_that_names_the_key_and_says_where_it_is_written()
	{
		Reports(Sealed).ShouldBe(
		[
			("VYSARA033", 6, "Background=\"{StaticResource Ink}\"", "{StaticResource Ink} finds nothing: the markup writes 'Ink' only after it, at line 9, in the Grid's resources; write it first"),
			("VYSARA033", 8, "BasedOn=\"{StaticResource Base}\"", "{StaticResource Base} finds nothing: the only 'Base' around it is the resource it is written in; write the one it should find above that, or name another"),
			("VYSARA033", 13, "BasedOn=\"{StaticResource Plain}\"", "{StaticResource Plain} finds nothing: the markup writes 'Plain' only after it, at line 14, in the StackPanel's resources; write it first"),
		]);
		Reports(Derivable).ShouldBe(
		[
			("VYSARA034", 6, "Background=\"{StaticResource Ink}\"", "{StaticResource Ink} finds nothing unless C# supplies one: the markup writes 'Ink' only after it, at line 9, in the Grid's resources; write it first"),
			("VYSARA034", 13, "BasedOn=\"{StaticResource Plain}\"", "{StaticResource Plain} finds nothing unless C# supplies one: the markup writes 'Plain' only after it, at line 14, in the ContentControl's resources; write it first"),
		]);

		static IEnumerable<(string Id, int Line, string At, string Message)> Reports(string root)
		{
			var xaml = $$"""
				<{{root}} xmlns="https://github.com/AtomicBlom/Vysara/ui"
				          xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
				          x:Class="Demo.V">
					<Grid>
						<Border Width="10"
						        Background="{StaticResource Ink}" />
						<Grid.Resources>
							<Style x:Key="Base" TargetType="Border" BasedOn="{StaticResource Base}" />
							<SolidColorBrush x:Key="Ink" Color="Red" />
						</Grid.Resources>
					</Grid>
					<{{root}}.Resources>
						<Style x:Key="Derived" TargetType="Border" BasedOn="{StaticResource Plain}" />
						<Style x:Key="Plain" TargetType="Border" />
					</{{root}}.Resources>
				</{{root}}>
				""";
			return XamlGeneratorHarness.Run(xaml).Diagnostics.Select(d => (d.Id, d.Location.GetLineSpan().StartLinePosition.Line + 1,
				xaml.Substring(d.Location.SourceSpan.Start, d.Location.SourceSpan.Length), d.GetMessage()));
		}
	}

	/// <summary>A resource that couldn't be built is reported itself, and what names it isn't.</summary>
	[Test]
	public void What_names_a_resource_that_is_an_error_is_not_reported_too() =>
		XamlGeneratorHarness.Run("""
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            x:Class="Demo.V">
				<StackPanel.Resources><Nope x:Key="Ink" /></StackPanel.Resources>
				<Border Background="{StaticResource Ink}" />
			</StackPanel>
			""").DiagnosticIds().ShouldBe(["VYSARA003"]);
}
