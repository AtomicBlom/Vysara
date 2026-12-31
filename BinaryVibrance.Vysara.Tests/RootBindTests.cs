using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Drawing;
using BinaryVibrance.Vysara.Tests.Sample;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// <c>{vysara:RootBind}</c>: an <c>{x:Bind}</c>, its grammar and defaults, whose paths start at the view's root (the
/// x:Class instance) wherever it is, so inside a DataTemplate it reaches past the row's item to the view that holds the
/// template, and a row's button calls the view's command with the row as its parameter. A row follows the view's model as
/// it follows its item, only while it is in a live tree, so a view model that outlives the row holds none of it. One in a
/// ControlTemplate, which has no view's root, is reported, and so is anything an <c>{x:Bind}</c> would report.
/// </summary>
public sealed class RootBindTests
{
	private static (RootBindView View, UIRoot Root) Live()
	{
		var view = new RootBindView();
		var root = new UIRoot(new DrawListId(0)) { Content = view };
		return (view, root);
	}

	// The realized row of line `index`: the currency it shows, its button, its toggle, and the currency its note shows.
	private static (TextBlock Currency, Button Decide, ToggleButton Notes, TextBlock NoteCurrency) Row(RootBindView view, int index)
	{
		var row = (StackPanel)view.Lines.ItemsHost!.Children[index];
		var notes = (ItemsControl)row.Children[4];
		return ((TextBlock)row.Children[1], (Button)row.Children[2], (ToggleButton)row.Children[3], (TextBlock)notes.ItemsHost!.Children[0]);
	}

	[Test]
	public void A_rows_button_calls_the_views_command_with_its_row()
	{
		var (view, _) = Live();

		Row(view, 1).Decide.PerformClick();

		view.ViewModel.Decided.ShouldBe([view.ViewModel.Lines[1]]);
	}

	[Test]
	public void The_views_command_enables_each_rows_button_by_its_row()
	{
		var (view, _) = Live();
		Row(view, 2).Decide.IsEnabled.ShouldBeTrue();

		view.ViewModel.Lines[2].IsOpen = false;
		view.ViewModel.DecideCommand.RaiseCanExecuteChanged();

		Row(view, 2).Decide.IsEnabled.ShouldBeFalse();
		Row(view, 0).Decide.IsEnabled.ShouldBeTrue();
	}

	[Test]
	public void A_view_value_shown_in_every_row_follows_the_view()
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
			Row(view, i).NoteCurrency.Text.ShouldBe("USD"); // a template nested in the row reaches the view too
		}
	}

	[Test]
	public void A_rows_TwoWay_binding_writes_back_to_the_view()
	{
		var (view, _) = Live();
		Row(view, 2).Notes.IsChecked.ShouldBe(false);

		Row(view, 0).Notes.PerformClick();

		view.ViewModel.ShowNotes.ShouldBeTrue();
		Row(view, 2).Notes.IsChecked.ShouldBe(true);
	}

	[Test]
	public void A_removed_row_lets_the_view_go()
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
	public void Rows_listen_to_the_view_only_while_in_a_live_tree_and_catch_up_on_joining()
	{
		var view = new RootBindView();
		var viewModel = view.ViewModel;
		viewModel.Listeners.ShouldBe(0); // nothing is read until the view joins a live tree, as in WinUI

		var root = new UIRoot(new DrawListId(0)) { Content = view };
		var currency = Row(view, 0).Currency;
		currency.Text.ShouldBe("EUR");
		viewModel.Listeners.ShouldBe(1 + 3 * 2); // the view's own binding, its heading's, then each row and its note
		viewModel.DecideCommand.Listeners.ShouldBe(3);

		root.Content = null;
		viewModel.Listeners.ShouldBe(1); // the view's own keeps listening, as WinUI's do; no row is live
		viewModel.DecideCommand.Listeners.ShouldBe(0);
		viewModel.Currency = "USD";
		currency.Text.ShouldBe("EUR"); // not live: not listening

		root.Content = view;
		currency.Text.ShouldBe("USD"); // joining reads the view again
		viewModel.Listeners.ShouldBe(1 + 3 * 2);
		viewModel.DecideCommand.Listeners.ShouldBe(3);
	}

	// The one row of `list` in RootBindOrderView: the element declared below the lists read once, the view's caption read
	// once, and the caption followed.
	private static (string Later, string CaptionOnce, string Caption) OrderRow(ItemsControl list)
	{
		var row = (StackPanel)list.ItemsHost!.Children[0];
		return (((TextBlock)row.Children[0]).Text, ((TextBlock)row.Children[1]).Text, ((TextBlock)row.Children[2]).Text);
	}

	/// <summary>An items control given its items by a {StaticResource} builds its rows while the view is still being built,
	/// when an element declared below it isn't there yet. A row reads the view again as it joins a live tree, so it shows the
	/// element once it is live, as a row built once the view is shows it from the start.</summary>
	[Test]
	public void A_row_built_before_the_view_is_reads_an_element_declared_below_it_once_live()
	{
		var view = new RootBindOrderView();
		OrderRow(view.Early).Later.ShouldBe(""); // built before Later was

		_ = new UIRoot(new DrawListId(0)) { Content = view };
		OrderRow(view.Early).Later.ShouldBe("later");
		OrderRow(view.Deferred).Later.ShouldBe("later"); // built as the view's bindings are read, once it is live
	}

	/// <summary>What the view's constructor sets after InitializeComponent reaches every row as it joins a live tree,
	/// Mode=OneTime too.</summary>
	[Test]
	public void A_view_value_set_after_InitializeComponent_reaches_rows_as_they_join_a_live_tree()
	{
		var view = new RootBindOrderView();
		OrderRow(view.Early).CaptionOnce.ShouldBe("unset");

		_ = new UIRoot(new DrawListId(0)) { Content = view };
		OrderRow(view.Early).ShouldBe(("later", "set after", "set after"));
		OrderRow(view.Deferred).ShouldBe(("later", "set after", "set after"));
	}

	/// <summary>A OneTime RootBind is read as its row joins a live tree, not followed while it is there.</summary>
	[Test]
	public void A_OneTime_RootBind_is_read_again_on_joining_but_not_followed()
	{
		var view = new RootBindOrderView();
		var root = new UIRoot(new DrawListId(0)) { Content = view };

		view.Caption = "changed";
		OrderRow(view.Deferred).CaptionOnce.ShouldBe("set after");
		OrderRow(view.Deferred).Caption.ShouldBe("changed");

		root.Content = null;
		root.Content = view;
		OrderRow(view.Deferred).CaptionOnce.ShouldBe("changed");
	}

	/// <summary>A row's bindings are read in the order the markup gives them, its OneTime RootBinds among the rest, as it is
	/// built and as it joins a live tree: a ComboBox's choices from the view arrive before the index that picks among them,
	/// which the ComboBox would take as no choice while it had none. Rows built while InitializeComponent runs, and rows
	/// built once their items are bound, both show their row's choice.</summary>
	[Test]
	public void A_rows_choices_from_the_view_arrive_before_the_index_that_picks_among_them()
	{
		var view = new RootBindChoiceView();
		_ = new UIRoot(new DrawListId(0)) { Content = view };

		var early = (ComboBox)view.Early.ItemsHost!.Children[0];
		var deferred = (ComboBox)view.Deferred.ItemsHost!.Children[0];
		early.Choices().Count.ShouldBe(3);
		early.SelectedIndex.ShouldBe(1);
		deferred.Choices().Count.ShouldBe(3);
		deferred.SelectedIndex.ShouldBe(2);
		view.Rows[0].Choice.ShouldBe(2);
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
			public static class Fmt
			{
				public static string Upper(string text) => text.ToUpperInvariant();
			}
		}
		""";

	// A view whose root, a ContentControl, is the view's class itself.
	private static string View(string body) => $$"""
		<ContentControl xmlns="https://github.com/AtomicBlom/Vysara/ui"
		                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
		                xmlns:vysara="https://github.com/AtomicBlom/Vysara/extensions"
		                xmlns:local="using:Demo"
		                x:Class="Demo.V">
		  <StackPanel>
		    {{body}}
		  </StackPanel>
		</ContentControl>
		""";

	// A row template over ViewModel.Rows holding `body`.
	private static string Rows(string body, string dataType = """ x:DataType="local:Row" """) => View($$"""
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
	public void A_DataTemplates_factory_takes_the_view_that_builds_it()
	{
		var text = Generated(Rows("""<TextBlock Text="{x:Bind Title}" />"""));

		text.ShouldContain("(global::Demo.V __page, global::System.Func<string, object?> __resources, object? __item)");
		System.Text.RegularExpressions.Regex.IsMatch(text, @"Factory = __item => __Template\d+\(this, __resources\d+, __item\)").ShouldBeTrue();
	}

	[Test]
	public void A_template_nested_in_a_template_takes_the_view_from_the_outer_one()
	{
		var text = Generated(Rows("""<ItemsControl ItemsSource="{x:Bind Tags}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="x:String"><TextBlock Text="{vysara:RootBind ViewModel.Caption}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>"""));

		System.Text.RegularExpressions.Regex.IsMatch(text, @"Factory = __item => __Template\d+\(__page, __resources, __item\)").ShouldBeTrue();
	}

	/// <summary>A RootBind is OneTime unless its Mode says otherwise, as an {x:Bind} is. The row's helper reads it as the row
	/// is built and again as it joins a live tree, with its others in markup order (ReadAll), and follows nothing for it;
	/// the row's item binding is still read once in the factory.</summary>
	[Test]
	public void A_RootBind_is_OneTime_read_as_the_row_is_built_and_as_it_joins_a_live_tree()
	{
		var text = Generated(Rows("""<Button Command="{vysara:RootBind ViewModel.Decide}" CommandParameter="{x:Bind}" />"""));

		text.ShouldContain(".CommandParameter = __data;");
		text.ShouldContain("internal global::Demo.V _page = null!;");
		text.ShouldContain(".Command = _page.ViewModel?.Decide;");
		System.Text.RegularExpressions.Regex.Matches(text, @"\bReadAll\(\);").Count.ShouldBe(2); // in Initialize and Attach
		text.ShouldContain("private void ReadAll()");
		text.ShouldNotContain("Track(_");
		text.ShouldNotContain(".Command = __page.");
	}

	[Test]
	public void A_OneWay_RootBind_is_followed_by_the_rows_helper_from_the_view()
	{
		var text = Generated(Rows("""<Button Command="{vysara:RootBind ViewModel.Decide, Mode=OneWay}" CommandParameter="{x:Bind}" />"""));

		text.ShouldContain("internal global::Demo.V _page = null!;");
		System.Text.RegularExpressions.Regex.IsMatch(text, @"new __Template\d+_Bindings\(__data\) \{ _page = __page, _e___t\d+ = __t\d+ \}").ShouldBeTrue();
		text.ShouldContain("Track(_page);");
		text.ShouldContain("Track(_page.ViewModel);");
		text.ShouldContain(".Command = _page.ViewModel?.Decide;");
	}

	[Test]
	public void A_TwoWay_RootBind_writes_back_to_the_view()
	{
		var text = Generated(Rows("""<ToggleButton IsChecked="{vysara:RootBind ViewModel.Busy, Mode=TwoWay}" />"""));

		text.ShouldContain("if (_page.ViewModel is { } __o) __o.Busy = (");
	}

	[Test]
	public void A_function_RootBinds_arguments_start_at_the_view()
	{
		var text = Generated(Rows("""<TextBlock Text="{vysara:RootBind local:Fmt.Upper(ViewModel.Caption), Mode=OneWay}" />"""));

		text.ShouldContain("global::Demo.Fmt.Upper(");
		text.ShouldContain("_page.ViewModel");
		text.ShouldContain("Track(_page.ViewModel);");
	}

	[Test]
	public void A_RootBind_with_no_path_is_the_view_itself()
	{
		var text = Generated(Rows("""<Border Tag="{vysara:RootBind}" />"""));

		text.ShouldMatch(@"\.Tag = _page;");
	}

	/// <summary>A template with no x:DataType holds its item as an object, and its live bindings, from the view or from a
	/// static member, still get a helper.</summary>
	[Test]
	[Arguments("""<TextBlock Text="{vysara:RootBind ViewModel.Caption, Mode=OneWay}" />""")]
	[Arguments("""<TextBlock Text="{x:Bind local:Defaults.Current.Caption, Mode=OneWay}" />""")]
	public void An_untyped_templates_live_bindings_get_a_helper(string body)
	{
		var text = Generated(Rows(body, dataType: ""));

		text.ShouldContain("private readonly object _root;");
		System.Text.RegularExpressions.Regex.IsMatch(text, @"new __Template\d+_Bindings\(__item\)").ShouldBeTrue();
		text.ShouldContain("global::BinaryVibrance.Vysara.Controls.DataTemplate.SetBindings(");
	}

	[Test]
	public void A_RootBind_path_may_start_at_a_named_element_of_the_view_declared_after_the_template()
	{
		var xaml = View("""
			<ItemsControl ItemsSource="{x:Bind ViewModel.Rows}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="local:Row"><TextBlock Text="{vysara:RootBind Title.Text}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>
			<TextBlock x:Name="Title" Text="t" />
			""");
		var text = Generated(xaml);

		text.ShouldContain(".Text = (_page.Title?.Text) ?? string.Empty;");
	}

	[Test]
	public void A_RootBind_on_the_view_itself_binds_as_its_x_Bind_would()
	{
		var text = Generated(View("""<TextBlock Text="{vysara:RootBind ViewModel.Caption, Mode=OneWay}" />"""));

		text.ShouldContain("Track(_root.ViewModel);");
		text.ShouldContain(".Text = (_root.ViewModel?.Caption) ?? string.Empty;");
	}

	/// <summary>RootBind is found through whatever prefix the extension namespace is mapped to, and only through that.</summary>
	[Test]
	public void A_RootBind_is_named_through_the_extension_namespaces_own_prefix()
	{
		var renamed = View("""<TextBlock xmlns:ext="https://github.com/AtomicBlom/Vysara/extensions" Text="{ext:RootBind ViewModel.Caption}" />""");
		Generated(renamed).ShouldContain(".Text = (_root.ViewModel?.Caption) ?? string.Empty;");

		XamlGeneratorHarness.Run(View("""<TextBlock Text="{local:RootBind ViewModel.Caption}" />"""), CodeBehind)
			.DiagnosticIds().ShouldBe(["VYSARA007"]);
	}

	/// <summary>WinUI's {Binding} is outside the subset whatever its form, an ElementName one included: Vysara has no
	/// DataContext, and RootBind is how a row reaches the view.</summary>
	[Test]
	[Arguments("""<TextBlock Text="{Binding Path=Title}" />""")]
	[Arguments("""<TextBlock Text="{Binding}" />""")]
	[Arguments("""<TextBlock Text="{Binding ElementName=Root, Path=ViewModel.Caption}" />""")]
	[Arguments("""<TextBlock Text="{vysara:RootBind ViewModel.Caption, Converter=Upper}" />""")]
	public void A_form_outside_the_subset_is_VYSARA007(string body) =>
		XamlGeneratorHarness.Run(Rows(body), CodeBehind).DiagnosticIds().ShouldBe(["VYSARA007"]);

	[Test]
	public void A_name_the_extension_namespace_does_not_hold_is_VYSARA022()
	{
		var diagnostic = XamlGeneratorHarness.Run(Rows("""<TextBlock Text="{vysara:RootBinding ViewModel.Caption}" />"""), CodeBehind)
			.Diagnostics.ShouldHaveSingleItem();
		diagnostic.Id.ShouldBe("VYSARA022");
		diagnostic.GetMessage().ShouldContain("'RootBinding'");
	}

	/// <summary>A OneWay RootBind through an element's dependency property follows it, as WinUI's x:Bind does, through the
	/// element's RegisterPropertyChangedCallback, while the row is live.</summary>
	[Test]
	public void A_OneWay_RootBind_follows_an_elements_dependency_property()
	{
		var text = Generated(Rows("""<TextBlock Text="{vysara:RootBind Search.Text, Mode=OneWay}" />""").Replace("<StackPanel>", """<StackPanel><TextBox x:Name="Search" />"""));

		text.ShouldContain("TrackProperty(_page.Search, global::BinaryVibrance.Vysara.Controls.TextBox.TextProperty, _onValueChanged_0 ??= OnValueChanged_0);");
	}

	[Test]
	public void A_RootBind_in_a_ControlTemplate_is_VYSARA025_as_it_has_no_view()
	{
		var inTemplate = View("""<ContentControl><ContentControl.Template><ControlTemplate TargetType="ContentControl"><Border Tag="{vysara:RootBind ViewModel}" /></ControlTemplate></ContentControl.Template></ContentControl>""");
		var inItsRows = View("""<ContentControl><ContentControl.Template><ControlTemplate TargetType="ContentControl"><ItemsControl><ItemsControl.ItemTemplate><DataTemplate><Border Tag="{vysara:RootBind ViewModel}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl></ControlTemplate></ContentControl.Template></ContentControl>""");

		foreach (var xaml in new[] { inTemplate, inItsRows })
		{
			var diagnostic = XamlGeneratorHarness.Run(xaml, CodeBehind).Diagnostics.ShouldHaveSingleItem();
			diagnostic.Id.ShouldBe("VYSARA025");
			diagnostic.GetMessage().ShouldContain("no view's root");
			diagnostic.GetMessage().ShouldContain("{vysara:RootBind} in a ControlTemplate");
			At(diagnostic, xaml).ShouldStartWith("""Tag="{vysara:RootBind ViewModel}" """);
		}
	}

	/// <summary>An ItemsPanelTemplate builds its panel with no view's root to start at either, and the report names it, at the
	/// binding's own line and column.</summary>
	[Test]
	public void A_RootBind_in_an_ItemsPanelTemplate_is_VYSARA025_and_says_so()
	{
		var xaml = View("""<ItemsControl><ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Tag="{vysara:RootBind ViewModel}" /></ItemsPanelTemplate></ItemsControl.ItemsPanel></ItemsControl>""");

		var diagnostic = XamlGeneratorHarness.Run(xaml, CodeBehind).Diagnostics.ShouldHaveSingleItem();
		diagnostic.Id.ShouldBe("VYSARA025");
		diagnostic.GetMessage().ShouldContain("{vysara:RootBind} in an ItemsPanelTemplate");
		diagnostic.GetMessage().ShouldNotContain("ControlTemplate");
		At(diagnostic, xaml).ShouldStartWith("""Tag="{vysara:RootBind ViewModel}" """);
	}

	// The markup from where a diagnostic points, its line and column in Test.xaml, to the end of that line.
	private static string At(Microsoft.CodeAnalysis.Diagnostic diagnostic, string xaml)
	{
		var span = diagnostic.Location.GetLineSpan();
		span.Path.ShouldBe("Test.xaml");
		return xaml.Split('\n')[span.StartLinePosition.Line][span.StartLinePosition.Character..];
	}

	[Test]
	[Arguments("""<TextBlock Text="{vysara:RootBind Nope.Caption}" />""", "VYSARA008")]                 // names nothing of the view
	[Arguments("""<TextBlock Text="{vysara:RootBind Title}" />""", "VYSARA008")]                        // the row's, not the view's
	[Arguments("""<TextBlock Text="{vysara:RootBind ViewModel.Caption, Mode=Sometimes}" />""", "VYSARA030")]
	[Arguments("""<TextBlock Text="{vysara:RootBind ViewModel.Nope}" />""", "VYSARA008")]
	[Arguments("""<Slider Value="{vysara:RootBind ViewModel.Caption}" />""", "VYSARA009")]
	[Arguments("""<Slider Value="{vysara:RootBind ViewModel.Count, Mode=TwoWay}" />""", "VYSARA028")]    // no setter
	[Arguments("""<Button ToolTipService.ToolTip="{vysara:RootBind ViewModel.Caption, Mode=TwoWay}" />""", "VYSARA028")]
	public void A_RootBind_that_does_not_resolve_is_reported(string body, string id) =>
		XamlGeneratorHarness.Run(Rows(body), CodeBehind).DiagnosticIds().ShouldBe([id]);

	[Test]
	public void An_attached_property_binds_from_the_view()
	{
		var text = Generated(Rows("""<Border ToolTipService.ToolTip="{vysara:RootBind ViewModel.Caption}" />"""));

		text.ShouldContain("global::BinaryVibrance.Vysara.Controls.ToolTipService.SetToolTip(_e_");
	}
}
