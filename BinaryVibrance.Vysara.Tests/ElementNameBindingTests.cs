using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Drawing;
using BinaryVibrance.Vysara.Tests.Sample;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// <c>{Binding ElementName=…, Path=…}</c>, WinUI's way for markup to start at an element of the page, compiled as an
/// <c>{x:Bind}</c> is: inside a DataTemplate it reaches past the row's item to the page, so a row's button calls the page's
/// command with the row as its parameter. A row follows the page's view model as it follows its item, only while it is in
/// a live tree, so a view model that outlives the row holds none of it. The forms WinUI's <c>{Binding}</c> takes that
/// can't be resolved as the view is built (a DataContext, a converter, a RelativeSource) are reported, and so is one in a
/// ControlTemplate, which has no page.
/// </summary>
public sealed class ElementNameBindingTests
{
	private static (ElementNameView View, UIRoot Root) Live()
	{
		var view = new ElementNameView();
		var root = new UIRoot(new DrawListId(0)) { Content = view };
		return (view, root);
	}

	// The realized row of line `index`: the currency it shows, its button, its toggle, and the currency its note shows.
	private static (TextBlock Currency, Button Decide, ToggleButton Notes, TextBlock NoteCurrency) Row(ElementNameView view, int index)
	{
		var row = (StackPanel)view.Lines.ItemsHost!.Children[index];
		var notes = (ItemsControl)row.Children[4];
		return ((TextBlock)row.Children[1], (Button)row.Children[2], (ToggleButton)row.Children[3], (TextBlock)notes.ItemsHost!.Children[0]);
	}

	[Test]
	public void A_rows_button_calls_the_pages_command_with_its_row()
	{
		var (view, _) = Live();

		Row(view, 1).Decide.PerformClick();

		view.ViewModel.Decided.ShouldBe([view.ViewModel.Lines[1]]);
	}

	[Test]
	public void The_pages_command_enables_each_rows_button_by_its_row()
	{
		var (view, _) = Live();
		Row(view, 2).Decide.IsEnabled.ShouldBeTrue();

		view.ViewModel.Lines[2].IsOpen = false;
		view.ViewModel.DecideCommand.RaiseCanExecuteChanged();

		Row(view, 2).Decide.IsEnabled.ShouldBeFalse();
		Row(view, 0).Decide.IsEnabled.ShouldBeTrue();
	}

	[Test]
	public void A_page_value_shown_in_every_row_follows_the_page()
	{
		var (view, _) = Live();
		view.Heading.Text.ShouldBe("EUR");
		Row(view, 0).Currency.Text.ShouldBe("EUR");
		Row(view, 2).NoteCurrency.Text.ShouldBe("EUR");

		view.ViewModel.Currency = "USD";

		view.Heading.Text.ShouldBe("USD");
		for (var i = 0; i < 3; i++)
		{
			Row(view, i).Currency.Text.ShouldBe("USD");
			Row(view, i).NoteCurrency.Text.ShouldBe("USD"); // a template nested in the row reaches the page too
		}
	}

	[Test]
	public void A_rows_TwoWay_binding_writes_back_to_the_page()
	{
		var (view, _) = Live();
		Row(view, 2).Notes.IsChecked.ShouldBe(false);

		Row(view, 0).Notes.PerformClick();

		view.ViewModel.ShowNotes.ShouldBeTrue();
		Row(view, 2).Notes.IsChecked.ShouldBe(true);
	}

	[Test]
	public void A_removed_row_lets_the_page_go()
	{
		var (view, _) = Live();
		var viewModel = view.ViewModel;
		var currency = Row(view, 1).Currency;
		var listeners = viewModel.Listeners;
		var commandListeners = viewModel.DecideCommand.Listeners;

		viewModel.Lines.RemoveAt(1);

		// The row's helper, and its note's, stopped listening to the view model, and its button to the command.
		viewModel.Listeners.ShouldBe(listeners - 2);
		viewModel.DecideCommand.Listeners.ShouldBe(commandListeners - 1);
		viewModel.Currency = "USD";
		currency.Text.ShouldBe("EUR");
	}

	[Test]
	public void Rows_listen_to_the_page_only_while_in_a_live_tree_and_catch_up_on_joining()
	{
		var view = new ElementNameView();
		var viewModel = view.ViewModel;
		var currency = Row(view, 0).Currency;
		viewModel.Listeners.ShouldBe(1); // the page's own binding, its heading's; no row is live
		viewModel.DecideCommand.Listeners.ShouldBe(0);

		viewModel.Currency = "USD";
		currency.Text.ShouldBe("EUR"); // not live: not listening

		var root = new UIRoot(new DrawListId(0)) { Content = view };
		currency.Text.ShouldBe("USD"); // joining reads the page again
		viewModel.Listeners.ShouldBe(1 + 3 * 2); // each row and its note
		viewModel.DecideCommand.Listeners.ShouldBe(3);

		root.Content = null;
		viewModel.Listeners.ShouldBe(1);
		viewModel.DecideCommand.Listeners.ShouldBe(0);
		viewModel.Currency = "GBP";
		currency.Text.ShouldBe("USD");
	}

	// The one row of `list` in ElementNameOrderView: the element declared below the lists read once, the page's caption
	// read once, and the caption followed.
	private static (string Later, string CaptionOnce, string Caption) OrderRow(ItemsControl list)
	{
		var row = (StackPanel)list.ItemsHost!.Children[0];
		return (((TextBlock)row.Children[0]).Text, ((TextBlock)row.Children[1]).Text, ((TextBlock)row.Children[2]).Text);
	}

	/// <summary>An items control given its items by a {StaticResource} builds its rows while the page is still being built,
	/// when an element declared below it isn't there yet. A row reads the page again as it joins a live tree, so it shows the
	/// element once it is live, as a row built once the page is shows it from the start.</summary>
	[Test]
	public void A_row_built_before_the_page_is_reads_an_element_declared_below_it_once_live()
	{
		var view = new ElementNameOrderView();
		OrderRow(view.Early).Later.ShouldBe(""); // built before Later was
		OrderRow(view.Deferred).Later.ShouldBe("later");

		_ = new UIRoot(new DrawListId(0)) { Content = view };
		OrderRow(view.Early).Later.ShouldBe("later");
		OrderRow(view.Deferred).Later.ShouldBe("later");
	}

	/// <summary>What the page's constructor sets after InitializeComponent reaches every row as it joins a live tree,
	/// Mode=OneTime too.</summary>
	[Test]
	public void A_page_value_set_after_InitializeComponent_reaches_rows_as_they_join_a_live_tree()
	{
		var view = new ElementNameOrderView();
		OrderRow(view.Early).CaptionOnce.ShouldBe("unset");
		OrderRow(view.Deferred).CaptionOnce.ShouldBe("unset");

		_ = new UIRoot(new DrawListId(0)) { Content = view };
		OrderRow(view.Early).ShouldBe(("later", "set after", "set after"));
		OrderRow(view.Deferred).ShouldBe(("later", "set after", "set after"));
	}

	/// <summary>A OneTime page binding is read as its row joins a live tree, not followed while it is there.</summary>
	[Test]
	public void A_OneTime_page_binding_is_read_again_on_joining_but_not_followed()
	{
		var view = new ElementNameOrderView();
		var root = new UIRoot(new DrawListId(0)) { Content = view };

		view.Caption = "changed";
		OrderRow(view.Deferred).CaptionOnce.ShouldBe("set after");
		OrderRow(view.Deferred).Caption.ShouldBe("changed");

		root.Content = null;
		root.Content = view;
		OrderRow(view.Deferred).CaptionOnce.ShouldBe("changed");
	}

	// --- Generator ---

	private const string CodeBehind = """
		namespace Demo
		{
			public partial class V
			{
				public Vm ViewModel { get; } = new();
			}
			public sealed class Vm : System.ComponentModel.INotifyPropertyChanged
			{
				public string Caption { get; set; } = "";
				public bool Busy { get; set; }
				public int Count { get; }
				public System.Windows.Input.ICommand? Decide { get; set; }
				public System.Collections.Generic.List<Row> Rows { get; } = new();
				public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
			}
			public sealed class Row
			{
				public string Title { get; set; } = "";
				public string[] Tags { get; } = [];
			}
			public static class Defaults
			{
				public static Vm Current { get; } = new();
			}
		}
		""";

	// A view with an unsealed root named Root, which is the page itself.
	private static string Page(string body) => $$"""
		<ContentControl xmlns="https://github.com/AtomicBlom/Vysara/ui"
		                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
		                xmlns:local="using:Demo"
		                x:Class="Demo.V"
		                x:Name="Root">
		  <StackPanel>
		    {{body}}
		  </StackPanel>
		</ContentControl>
		""";

	// A row template over ViewModel.Rows holding `body`.
	private static string Rows(string body, string dataType = """ x:DataType="local:Row" """) => Page($$"""
		<ItemsControl ItemsSource="{x:Bind ViewModel.Rows}"><ItemsControl.ItemTemplate><DataTemplate{{dataType}}>{{body}}</DataTemplate></ItemsControl.ItemTemplate></ItemsControl>
		""");

	private static string Generated(string xaml)
	{
		var result = XamlGeneratorHarness.Run(xaml, CodeBehind);
		result.DiagnosticIds().ShouldBeEmpty();
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind).ShouldBeEmpty();
		return result.AllGeneratedText();
	}

	[Test]
	public void A_DataTemplates_factory_takes_the_page_that_builds_it()
	{
		var text = Generated(Rows("""<TextBlock Text="{x:Bind Title}" />"""));

		text.ShouldContain("(global::Demo.V __page, object? __item)");
		System.Text.RegularExpressions.Regex.IsMatch(text, @"Factory = __item => __Template\d+\(this, __item\)").ShouldBeTrue();
	}

	[Test]
	public void A_template_nested_in_a_template_takes_the_page_from_the_outer_one()
	{
		var text = Generated(Rows("""<ItemsControl ItemsSource="{x:Bind Tags}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="x:String"><TextBlock Text="{Binding ElementName=Root, Path=ViewModel.Caption}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>"""));

		System.Text.RegularExpressions.Regex.IsMatch(text, @"Factory = __item => __Template\d+\(__page, __item\)").ShouldBeTrue();
	}

	/// <summary>A OneTime page binding is read by the row's helper as the row is built and again as it joins a live tree
	/// (ReadOnce), and nothing is followed for it; the row's item binding is still read once in the factory.</summary>
	[Test]
	public void A_OneTime_page_binding_is_read_as_the_row_is_built_and_as_it_joins_a_live_tree()
	{
		var text = Generated(Rows("""<Button Command="{Binding ElementName=Root, Path=ViewModel.Decide, Mode=OneTime}" CommandParameter="{x:Bind}" />"""));

		text.ShouldContain(".CommandParameter = __data;");
		text.ShouldContain("internal global::Demo.V _page = null!;");
		text.ShouldContain(".Command = _page.ViewModel?.Decide;");
		System.Text.RegularExpressions.Regex.Matches(text, @"\bReadOnce\(\);").Count.ShouldBe(2); // in Initialize and Attach
		text.ShouldContain("public void ReadOnce()");
		text.ShouldNotContain("Track(_");
		text.ShouldNotContain(".Command = __page.");
	}

	[Test]
	public void A_OneWay_page_binding_is_followed_by_the_rows_helper_from_the_page()
	{
		var text = Generated(Rows("""<Button Command="{Binding ElementName=Root, Path=ViewModel.Decide}" CommandParameter="{x:Bind}" />"""));

		text.ShouldContain("internal global::Demo.V _page = null!;");
		System.Text.RegularExpressions.Regex.IsMatch(text, @"new __Template\d+_Bindings\(__data\) \{ _page = __page, _e___t\d+ = __t\d+ \}").ShouldBeTrue();
		text.ShouldContain("Track(_page);");
		text.ShouldContain("Track(_page.ViewModel);");
		text.ShouldContain(".Command = _page.ViewModel?.Decide;");
	}

	[Test]
	public void A_TwoWay_page_binding_writes_back_to_the_page()
	{
		var text = Generated(Rows("""<ToggleButton IsChecked="{Binding ElementName=Root, Path=ViewModel.Busy, Mode=TwoWay}" />"""));

		text.ShouldContain("if (_page.ViewModel is { } __o) __o.Busy = (");
	}

	/// <summary>A template with no x:DataType holds its item as an object, and its live bindings, from the page or from a
	/// static member, still get a helper.</summary>
	[Test]
	[Arguments("""<TextBlock Text="{Binding ElementName=Root, Path=ViewModel.Caption}" />""")]
	[Arguments("""<TextBlock Text="{x:Bind local:Defaults.Current.Caption, Mode=OneWay}" />""")]
	public void An_untyped_templates_live_bindings_get_a_helper(string body)
	{
		var text = Generated(Rows(body, dataType: ""));

		text.ShouldContain("private readonly object _root;");
		System.Text.RegularExpressions.Regex.IsMatch(text, @"new __Template\d+_Bindings\(__item\)").ShouldBeTrue();
		text.ShouldContain("global::BinaryVibrance.Vysara.Controls.DataTemplate.SetBindings(");
	}

	[Test]
	public void ElementName_starts_at_a_named_element_of_the_page_declared_after_the_template()
	{
		var xaml = Page("""
			<ItemsControl ItemsSource="{x:Bind ViewModel.Rows}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="local:Row"><TextBlock Text="{Binding ElementName=Title, Path=Text, Mode=OneTime}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>
			<TextBlock x:Name="Title" Text="t" />
			""");
		var text = Generated(xaml);

		text.ShouldContain(".Text = (_page.Title?.Text) ?? string.Empty;");
	}

	[Test]
	public void ElementName_on_the_page_binds_as_an_x_Bind_from_the_page()
	{
		var text = Generated(Page("""<TextBlock Text="{Binding ElementName=Root, Path=ViewModel.Caption}" />"""));

		text.ShouldContain("Track(_root.ViewModel);");
		text.ShouldContain(".Text = (_root.ViewModel?.Caption) ?? string.Empty;");
	}

	/// <summary>A sealed root's name is the field the page keeps it in, so a path from it starts there; the root may be
	/// named Root, the field it has without a name.</summary>
	[Test]
	public void A_sealed_root_named_Root_is_reached_through_its_field()
	{
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            xmlns:local="using:Demo"
			            x:Class="Demo.V"
			            x:Name="Root">
			  <ItemsControl ItemsSource="{x:Bind ViewModel.Rows}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="local:Row"><Border Tag="{Binding ElementName=Root, Path=Tag, Mode=OneTime}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>
			</StackPanel>
			""";
		var text = Generated(xaml);

		text.ShouldContain("internal BinaryVibrance.Vysara.Controls.StackPanel Root = null!;");
		text.ShouldContain(".Tag = _page.Root?.Tag;");
	}

	[Test]
	public void The_root_may_be_named_Root()
	{
		Generated(Page("""<TextBlock Text="{x:Bind ViewModel.Caption}" />"""));
		XamlGeneratorHarness.Run(Page("""<TextBlock x:Name="Root" />"""), CodeBehind).DiagnosticIds().ShouldBe(["VYSARA011"]); // but nothing else may
	}

	[Test]
	[Arguments("""<TextBlock Text="{Binding Path=Title}" />""")]                                                         // no ElementName: a DataContext
	[Arguments("""<TextBlock Text="{Binding}" />""")]
	[Arguments("""<TextBlock Text="{Binding ElementName=Root, Path=ViewModel.Caption, Converter={StaticResource Upper}}" />""")]
	[Arguments("""<TextBlock Text="{Binding Path=Caption, RelativeSource={RelativeSource Mode=TemplatedParent}}" />""")]
	[Arguments("""<TextBlock Text="{Binding ElementName=Root, Path=ViewModel.Caption, UpdateSourceTrigger=PropertyChanged}" />""")]
	[Arguments("""<TextBlock Text="{Binding ElementName=Root, Path=ViewModel.Rows[0].Title}" />""")]                    // an indexer
	[Arguments("""<TextBlock x:Name="Own" Text="{Binding ElementName=Own, Path=Tag, Mode=OneTime}" />""")]             // its template's own element
	public void A_form_outside_the_subset_is_VYSARA025(string body) =>
		XamlGeneratorHarness.Run(Rows(body), CodeBehind).DiagnosticIds().ShouldBe(["VYSARA025"]);

	/// <summary>An element raises no PropertyChanged, so a OneWay {Binding} to its dependency property, which WinUI's would
	/// follow, is reported rather than read once; Mode=OneTime reads it once.</summary>
	[Test]
	public void Following_an_elements_dependency_property_is_VYSARA025()
	{
		XamlGeneratorHarness.Run(Page("""<TextBox x:Name="Search" /><TextBlock Text="{Binding ElementName=Search, Path=Text}" />"""), CodeBehind)
			.DiagnosticIds().ShouldBe(["VYSARA025"]);
		Generated(Page("""<TextBox x:Name="Search" /><TextBlock Text="{Binding ElementName=Search, Path=Text, Mode=OneTime}" />"""));
	}

	[Test]
	public void ElementName_in_a_ControlTemplate_is_VYSARA025_as_it_has_no_page()
	{
		var inTemplate = Page("""<ContentControl><ContentControl.Template><ControlTemplate TargetType="ContentControl"><Border Tag="{Binding ElementName=Root, Path=ViewModel, Mode=OneTime}" /></ControlTemplate></ContentControl.Template></ContentControl>""");
		var inItsRows = Page("""<ContentControl><ContentControl.Template><ControlTemplate TargetType="ContentControl"><ItemsControl><ItemsControl.ItemTemplate><DataTemplate><Border Tag="{Binding ElementName=Root, Path=ViewModel, Mode=OneTime}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl></ControlTemplate></ContentControl.Template></ContentControl>""");

		foreach (var xaml in new[] { inTemplate, inItsRows })
		{
			var diagnostic = XamlGeneratorHarness.Run(xaml, CodeBehind).Diagnostics.ShouldHaveSingleItem();
			diagnostic.Id.ShouldBe("VYSARA025");
			diagnostic.GetMessage().ShouldContain("no page");
		}
	}

	[Test]
	[Arguments("""<TextBlock Text="{Binding ElementName=Nope, Path=ViewModel.Caption}" />""", "VYSARA017")]        // names no element
	[Arguments("""<TextBlock Text="{Binding ElementName=Root, Path=ViewModel.Caption, Mode=Sometimes}" />""", "VYSARA017")]
	[Arguments("""<TextBlock Text="{Binding ElementName=Root, Path=ViewModel.Nope}" />""", "VYSARA008")]
	[Arguments("""<Slider Value="{Binding ElementName=Root, Path=ViewModel.Caption}" />""", "VYSARA009")]
	[Arguments("""<Slider Value="{Binding ElementName=Root, Path=ViewModel.Count, Mode=TwoWay}" />""", "VYSARA028")] // no setter
	[Arguments("""<Button ToolTipService.ToolTip="{Binding ElementName=Root, Path=ViewModel.Caption, Mode=TwoWay}" />""", "VYSARA028")]
	public void A_binding_that_does_not_resolve_is_reported(string body, string id) =>
		XamlGeneratorHarness.Run(Rows(body), CodeBehind).DiagnosticIds().ShouldBe([id]);

	[Test]
	public void An_attached_property_binds_from_the_page()
	{
		var text = Generated(Rows("""<Border ToolTipService.ToolTip="{Binding ElementName=Root, Path=ViewModel.Caption}" />"""));

		text.ShouldContain("global::BinaryVibrance.Vysara.Controls.ToolTipService.SetToolTip(_e_");
	}
}
