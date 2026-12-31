using Microsoft.CodeAnalysis;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// A {StaticResource} whose key an element around it writes, but only after it: VYSARA033 where nothing it looks in can
/// hold the key, and VYSARA034, a warning, where C# may have put it there. Each view here is built and run as well, with C#
/// that supplies the key and without, so the reports are held to what the generated lookup finds.
/// </summary>
public sealed class LateResourceTests
{
	private const string Ink = """<SolidColorBrush x:Key="Ink" Color="#33CC66" />""";
	private const string Other = """<SolidColorBrush x:Key="Other" Color="Blue" />""";
	private const string Base = """<Style x:Key="Base" TargetType="Border" />""";
	private const string Derived = """<Style x:Key="Derived" TargetType="Border" BasedOn="{StaticResource Base}" />""";
	private const string InkRow = """<ItemsControl.ItemTemplate><DataTemplate><Border Background="{StaticResource Ink}" /></DataTemplate></ItemsControl.ItemTemplate>""";
	private const string RowInk = "((Border)List.ItemTemplate!.Factory(null)).Background";

	// Build and run a view whose root is a `root` holding `body`, and evaluate `found`, the C# expression for what its
	// {StaticResource} found. With fromCode, the view's constructor puts an Ink and a Base in the view's Resources before
	// InitializeComponent, where the view is an element itself (its root is no sealed type), and a Card's puts them in its own.
	private static (Diagnostic[] Reported, object? Found) Run(string body, string found, bool fromCode, string root = "ContentControl")
	{
		var xaml = $$"""
			<{{root}} xmlns="https://github.com/AtomicBlom/Vysara/ui"
			          xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			          xmlns:vysara="https://github.com/AtomicBlom/Vysara/extensions"
			          xmlns:local="using:Demo"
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
			}
			""";
		var view = XamlGeneratorHarness.Load(xaml, codeBehind).GetType("Demo.V")!;
		return ([.. XamlGeneratorHarness.Run(xaml, codeBehind).Diagnostics], view.GetProperty("Found")!.GetValue(Activator.CreateInstance(view)));
	}

	public static IEnumerable<(string Form, string Body, string Found)> NeverFound() =>
	[
		("on an element above it", $$"""<Border x:Name="Box" Background="{StaticResource Ink}" /><ContentControl.Resources>{{Ink}}</ContentControl.Resources>""", "Box.Background"),
		("on the element itself", $$"""<Grid x:Name="Box" Background="{StaticResource Ink}"><Grid.Resources>{{Ink}}</Grid.Resources></Grid>""", "Box.Background"),
		("later in its own dictionary", $$"""<Grid x:Name="Box"><Grid.Resources>{{Derived}}{{Base}}</Grid.Resources></Grid>""", "((Style)Box.Resources![\"Derived\"]!).BasedOn"),
		("later in a merged dictionary", $$"""<Grid x:Name="Box"><Grid.Resources><ResourceDictionary>{{Derived}}<ResourceDictionary.MergedDictionaries><ResourceDictionary>{{Base}}</ResourceDictionary></ResourceDictionary.MergedDictionaries></ResourceDictionary></Grid.Resources></Grid>""", "((Style)Box.Resources![\"Derived\"]!).BasedOn"),
		("by the resource that names it", """<Grid x:Name="Box"><Grid.Resources><Style x:Key="Base" TargetType="Border" BasedOn="{StaticResource Base}" /></Grid.Resources></Grid>""", "((Style)Box.Resources![\"Base\"]!).BasedOn"),
		("from a style's setter", $$"""<Grid x:Name="Box"><Grid.Resources><Style x:Key="S" TargetType="Border"><Setter Property="Background" Value="{StaticResource Ink}" /></Style>{{Ink}}</Grid.Resources></Grid>""", "((Style)Box.Resources![\"S\"]!).Setters[0].Value"),
		("from an attached property", $$"""<TextBlock x:Name="Line" vysara:TextEffects.OutlineBrush="{StaticResource Ink}" /><ContentControl.Resources>{{Ink}}</ContentControl.Resources>""", "TextEffects.GetOutlineBrush(Line)"),
		("from an object that is no element", $$"""<TextBlock x:Name="Line"><TextBlock.TextHighlighters><TextHighlighter Foreground="{StaticResource Ink}" /></TextBlock.TextHighlighters><TextBlock.Resources>{{Ink}}</TextBlock.Resources></TextBlock>""", "Line.TextHighlighters[0].Foreground"),
		("from a visual state", $$"""<ContentControl x:Name="Host"><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><VisualState.Setters><Setter Target="Host.Background" Value="{StaticResource Ink}" /></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl><ContentControl.Resources>{{Ink}}</ContentControl.Resources>""", "VisualStateManager.GetVisualStateGroups(Host)[0].States[0].Setters[0].Value"),
		("from a row, on its items control", $$"""<ItemsControl x:Name="List">{{InkRow}}<ItemsControl.Resources>{{Ink}}</ItemsControl.Resources></ItemsControl>""", RowInk),
		("from a row, above its items control", $$"""<ItemsControl x:Name="List">{{InkRow}}</ItemsControl><ContentControl.Resources>{{Ink}}</ContentControl.Resources>""", RowInk),
		("from a row, inside the row", $$"""<ItemsControl x:Name="List"><ItemsControl.ItemTemplate><DataTemplate><Grid Background="{StaticResource Ink}"><Grid.Resources>{{Ink}}</Grid.Resources></Grid></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""", "((Grid)List.ItemTemplate!.Factory(null)).Background"),
		("from an items panel", $$"""<ItemsControl x:Name="List"><ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Background="{StaticResource Ink}" /></ItemsPanelTemplate></ItemsControl.ItemsPanel></ItemsControl><ContentControl.Resources>{{Ink}}</ContentControl.Resources>""", "List.ItemsPanel!.Factory().Background"),
	];

	/// <summary>An error is for a lookup that finds nothing whatever the application's C# does.</summary>
	[Test]
	[MethodDataSource(nameof(NeverFound))]
	public void A_key_nothing_it_looks_in_can_hold_is_VYSARA033(string form, string body, string found) => ShouldNeverBeFound(form, body, found);

	/// <summary>A view whose root is of a sealed type isn't an element: it makes its root as it is built, so its code-behind
	/// can put nothing in the root's resources first.</summary>
	[Test]
	public void A_key_later_in_the_dictionary_of_a_sealed_root_is_VYSARA033() =>
		ShouldNeverBeFound("sealed root", $"<StackPanel.Resources>{Derived}{Base}</StackPanel.Resources>", "((Style)Root.Resources![\"Derived\"]!).BasedOn", "StackPanel");

	private static void ShouldNeverBeFound(string form, string body, string found, string root = "ContentControl")
	{
		foreach (var fromCode in new[] { false, true })
		{
			var (reported, value) = Run(body, found, fromCode, root);
			value.ShouldBeNull(form);
			var error = reported.ShouldHaveSingleItem();
			error.Id.ShouldBe("VYSARA033", form);
			error.Severity.ShouldBe(DiagnosticSeverity.Error, form);
		}
	}

	public static IEnumerable<(string Form, string Body, string Found)> FoundOnlyFromCode() =>
	[
		("the view has resources, and an element inside it writes the key later", $$"""<ContentControl.Resources>{{Other}}</ContentControl.Resources><Grid><Border x:Name="Box" Background="{StaticResource Ink}" /><Grid.Resources>{{Ink}}</Grid.Resources></Grid>""", "Box.Background"),
		("later in the view's own dictionary", $$"""<ContentControl.Resources>{{Derived}}{{Base}}</ContentControl.Resources>""", "((Style)Resources![\"Derived\"]!).BasedOn"),
		("on an application's own control", $$"""<local:Card x:Name="Own" Background="{StaticResource Ink}" /><ContentControl.Resources>{{Ink}}</ContentControl.Resources>""", "Own.Background"),
		("inside an application's own control", $$"""<Grid><local:Card><local:Card.Resources>{{Other}}</local:Card.Resources><Border x:Name="Box" Background="{StaticResource Ink}" /></local:Card><Grid.Resources>{{Ink}}</Grid.Resources></Grid>""", "Box.Background"),
		("from a row, below the view's resources", $$"""<ContentControl.Resources>{{Other}}</ContentControl.Resources><ItemsControl x:Name="List">{{InkRow}}<ItemsControl.Resources>{{Ink}}</ItemsControl.Resources></ItemsControl>""", RowInk),
	];

	/// <summary>Where the view or an application's own control is asked, its C# may have supplied the key, and a view that
	/// works must go on building.</summary>
	[Test]
	[MethodDataSource(nameof(FoundOnlyFromCode))]
	public void A_key_only_CSharp_can_have_supplied_is_VYSARA034(string form, string body, string found)
	{
		foreach (var fromCode in new[] { false, true })
		{
			var (reported, value) = Run(body, found, fromCode);
			(value is not null).ShouldBe(fromCode, form);
			var warning = reported.ShouldHaveSingleItem();
			warning.Id.ShouldBe("VYSARA034", form);
			warning.Severity.ShouldBe(DiagnosticSeverity.Warning, form);
		}
	}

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

	/// <summary>A key no element around it writes may be meant to come from C#, and so may one that only the resource naming
	/// it has, in the view's own dictionary; a ControlTemplate finds its keys from the control it is applied to.</summary>
	[Test]
	[Arguments("""<Border Background="{StaticResource Ink}" />""")]
	[Arguments("""<StackPanel><Grid><Grid.Resources><SolidColorBrush x:Key="Ink" Color="Red" /></Grid.Resources></Grid><Border Background="{StaticResource Ink}" /></StackPanel>""")]
	[Arguments("""<StackPanel><Border Background="{StaticResource Ink}" /><Grid><Grid.Resources><SolidColorBrush x:Key="Ink" Color="Red" /></Grid.Resources></Grid></StackPanel>""")]
	[Arguments("""<ContentControl.Resources><Style x:Key="Base" TargetType="Border" BasedOn="{StaticResource Base}" /></ContentControl.Resources>""")]
	[Arguments("""<ContentControl><ContentControl.Template><ControlTemplate><Border Background="{StaticResource Ink}" /></ControlTemplate></ContentControl.Template><ContentControl.Resources><SolidColorBrush x:Key="Ink" Color="Red" /></ContentControl.Resources></ContentControl>""")]
	[Arguments("""<ContentControl><ContentControl.Template><ControlTemplate><ItemsControl><ItemsControl.ItemTemplate><DataTemplate><Border Background="{StaticResource Ink}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl></ControlTemplate></ContentControl.Template><ContentControl.Resources><SolidColorBrush x:Key="Ink" Color="Red" /></ContentControl.Resources></ContentControl>""")]
	public void A_key_the_markup_says_nothing_of_is_not_reported(string body) =>
		Run(body, "null", fromCode: false).Reported.ShouldBeEmpty();

	/// <summary>The report is at the {StaticResource}, and says where the resource is.</summary>
	[Test]
	public void The_report_is_at_the_line_that_names_the_key_and_says_where_it_is_written()
	{
		const string xaml = """
			<ContentControl xmlns="https://github.com/AtomicBlom/Vysara/ui"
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
				<ContentControl.Resources>
					<Style x:Key="Derived" TargetType="Border" BasedOn="{StaticResource Plain}" />
					<Style x:Key="Plain" TargetType="Border" />
				</ContentControl.Resources>
			</ContentControl>
			""";

		XamlGeneratorHarness.Run(xaml).Diagnostics.Select(d => (d.Id, Line: d.Location.GetLineSpan().StartLinePosition.Line + 1, At: At(d), Message: d.GetMessage())).ShouldBe(
		[
			("VYSARA033", 6, "Background=\"{StaticResource Ink}\"", "{StaticResource Ink} finds nothing: the markup writes 'Ink' only after it, on the Grid at line 9; write it first"),
			("VYSARA033", 8, "BasedOn=\"{StaticResource Base}\"", "{StaticResource Base} finds nothing: the only 'Base' around it is the resource that names it"),
			("VYSARA034", 13, "BasedOn=\"{StaticResource Plain}\"", "{StaticResource Plain} finds nothing unless C# supplies one: the markup writes 'Plain' only after it, on the ContentControl at line 14; write it first"),
		]);

		static string At(Diagnostic diagnostic) => xaml.Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length);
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
