using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Drawing;
using BinaryVibrance.Vysara.Tests.Sample;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// <c>{x:Bind}</c> as WinUI's behaves. A view's bindings are first read as it joins a live tree (its root's
/// <c>Loading</c>), so the view model its constructor sets after <c>InitializeComponent</c> is what they show, and its
/// code-behind reads them again with <c>Bindings.Update()</c> or stops following them with <c>Bindings.StopTracking()</c>.
/// A path may start at a named element of the view, declared above or below the binding, and a OneWay one follows the
/// dependency properties of the elements it passes through. A function may be a method of the view, private or not, of
/// an object a path reaches, or of a template's item.
/// </summary>
public sealed class XBindLikeWinUiTests
{
	private static (WinUiBindView View, UIRoot Root) Live()
	{
		var view = new WinUiBindView();
		var root = new UIRoot(new DrawListId(0)) { Content = view.Root };
		return (view, root);
	}

	private static int RowCount(WinUiBindView view) => view.Rows.ItemsHost?.Children.Count ?? 0;

	[Test]
	public void A_views_bindings_are_read_as_it_joins_a_live_tree_so_what_its_constructor_sets_shows()
	{
		var view = new WinUiBindView();
		view.Caption.Text.ShouldBe("");
		view.Echo.Text.ShouldBe("");
		RowCount(view).ShouldBe(0);

		_ = new UIRoot(new DrawListId(0)) { Content = view.Root };
		view.Caption.Text.ShouldBe("set after");
		view.LiveCaption.Text.ShouldBe("set after");
		view.Echo.Text.ShouldBe("seed");
		RowCount(view).ShouldBe(2);
	}

	[Test]
	public void Joining_a_live_tree_again_reads_nothing_again()
	{
		var (view, root) = Live();
		view.ViewModel.Caption = "changed";

		root.Content = null;
		root.Content = view.Root;
		view.Caption.Text.ShouldBe("set after"); // OneTime, read once
		view.LiveCaption.Text.ShouldBe("changed");
	}

	[Test]
	public void Bindings_Update_reads_every_binding_again_and_follows_what_it_finds()
	{
		var (view, _) = Live();
		var old = view.ViewModel;
		view.ViewModel = new WinUiBindViewModel { Caption = "replaced" }; // the view raises no change notice for it
		view.LiveCaption.Text.ShouldBe("set after");

		view.UpdateBindings();
		view.Caption.Text.ShouldBe("replaced");
		view.LiveCaption.Text.ShouldBe("replaced");

		view.ViewModel.Caption = "followed";
		view.LiveCaption.Text.ShouldBe("followed");
		view.Caption.Text.ShouldBe("replaced");
		old.Caption = "forgotten";
		view.LiveCaption.Text.ShouldBe("followed");
	}

	[Test]
	public void Bindings_StopTracking_stops_following_until_the_view_joins_a_live_tree_again()
	{
		var (view, root) = Live();
		view.StopTrackingBindings();
		view.ViewModel.Caption = "unheard";
		view.Search.Text = "unheard";
		view.LiveCaption.Text.ShouldBe("set after");
		view.Echo.Text.ShouldBe("seed");

		root.Content = null;
		root.Content = view.Root;
		view.LiveCaption.Text.ShouldBe("unheard");
		view.Echo.Text.ShouldBe("unheard");
		view.ViewModel.Caption = "heard";
		view.LiveCaption.Text.ShouldBe("heard");
	}

	[Test]
	public void A_path_from_a_named_element_follows_its_dependency_property()
	{
		var (view, _) = Live();
		view.Echo.Text.ShouldBe("seed"); // Search is declared below Echo
		view.EchoOnce.Text.ShouldBe("seed");

		view.Search.Text = "typed";
		view.Echo.Text.ShouldBe("typed");
		view.EchoOnce.Text.ShouldBe("seed");
	}

	[Test]
	public void A_TwoWay_control_writes_back_only_once_the_bindings_are_read()
	{
		var view = new WinUiBindView();
		view.Volume.Value = 5;
		view.ViewModel.Volume.ShouldBe(30);

		_ = new UIRoot(new DrawListId(0)) { Content = view.Root };
		view.Volume.Value.ShouldBe(30);

		view.Volume.Value = 40;
		view.ViewModel.Volume.ShouldBe(40);
	}

	[Test]
	public void A_function_may_be_a_private_method_of_the_view()
	{
		var (view, _) = Live();
		view.Shouted.Text.ShouldBe("SET AFTER!");

		view.ViewModel.Caption = "quiet";
		view.Shouted.Text.ShouldBe("QUIET!");
	}

	[Test]
	public void A_function_may_be_a_method_of_what_a_path_reaches_and_follows_that_path()
	{
		var (view, _) = Live();
		view.Described.Text.ShouldBe("vm:seed");

		view.Search.Text = "q";
		view.Described.Text.ShouldBe("vm:q");

		view.ViewModel.Formatter = new WinUiBindFormatter("new");
		view.Described.Text.ShouldBe("new:q");
	}

	[Test]
	public void A_function_in_a_DataTemplate_may_be_a_method_of_the_item()
	{
		var (view, _) = Live();
		var rows = view.Rows.ItemsHost!.Children;

		((TextBlock)rows[0]).Text.ShouldBe("ax1");
		((TextBlock)rows[1]).Text.ShouldBe("bx2");
	}

	// --- What the generator writes ---

	private const string CodeBehind = """
		namespace Demo
		{
			public partial class V
			{
				public Vm ViewModel { get; } = new();
				private string Shout(string text) => text.ToUpperInvariant();
				private static string Quiet(string text) => text.ToLowerInvariant();
			}
			public sealed class Vm : System.ComponentModel.INotifyPropertyChanged
			{
				public string Caption { get; set; } = "";
				public Vm? Next { get; set; }
				public string Format(string text) => text;
				public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
			}
			public sealed class Item { public string Title { get; set; } = ""; public string Describe() => Title; }
		}
		""";

	private static string View(string body) => $"""
		<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
		            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
		            xmlns:local="using:Demo"
		            x:Class="Demo.V">
			{body}
		</StackPanel>
		""";

	private static string Generated(string xaml)
	{
		var result = XamlGeneratorHarness.Run(xaml, CodeBehind);
		result.DiagnosticIds().ShouldBeEmpty();
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind).ShouldBeEmpty();
		return result.AllGeneratedText();
	}

	[Test]
	public void A_views_bindings_are_read_at_its_roots_Loading_and_none_in_InitializeComponent()
	{
		var text = Generated("""
			<ContentControl xmlns="https://github.com/AtomicBlom/Vysara/ui"
			                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			                x:Class="Demo.V">
				<TextBlock x:Name="Label" Text="{x:Bind ViewModel.Caption}" />
			</ContentControl>
			""");

		text.ShouldContain("Bindings = new V_Bindings(this);");
		text.ShouldContain("this.Loading += Bindings.Loading;");
		text.ShouldContain("_root.Label.Text = ");
		System.Text.RegularExpressions.Regex.IsMatch(text, @"(?<!_root\.)\bLabel\.Text = ").ShouldBeFalse(); // InitializeComponent reads nothing
		text.ShouldContain("private V_Bindings Bindings = null!;");
	}

	[Test]
	public void A_sealed_roots_Loading_reads_the_bindings()
	{
		var text = Generated("""
			<TextBlock xmlns="https://github.com/AtomicBlom/Vysara/ui"
			           xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			           x:Class="Demo.V"
			           Text="{x:Bind ViewModel.Caption}" />
			""");

		text.ShouldContain("Root.Loading += Bindings.Loading;");
	}

	[Test]
	public void A_OneWay_path_through_an_elements_dependency_property_follows_it()
	{
		var text = Generated(View("""<TextBox x:Name="Search" /><TextBlock Text="{x:Bind Search.Text, Mode=OneWay}" />"""));

		text.ShouldContain("TrackProperty(_root.Search, global::BinaryVibrance.Vysara.Controls.TextBox.TextProperty);");
		text.ShouldContain("UnregisterPropertyChangedCallback(");
	}

	[Test]
	public void A_OneTime_path_through_an_elements_dependency_property_follows_nothing()
	{
		var text = Generated(View("""<TextBox x:Name="Search" /><TextBlock Text="{x:Bind Search.Text}" />"""));

		text.ShouldNotContain("TrackProperty(");
	}

	[Test]
	public void A_function_calls_a_method_of_the_view_of_what_a_path_reaches_or_of_the_item()
	{
		var text = Generated(View("""
			<TextBlock Text="{x:Bind Shout(ViewModel.Caption)}" />
			<TextBlock Text="{x:Bind Quiet(ViewModel.Caption)}" />
			<TextBlock Text="{x:Bind ViewModel.Next.Format(ViewModel.Caption), Mode=OneWay}" />
			<ItemsControl><ItemsControl.ItemTemplate><DataTemplate x:DataType="local:Item"><TextBlock Text="{x:Bind Describe()}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>
			"""));

		text.ShouldContain("_root.Shout(");
		text.ShouldContain("global::Demo.V.Quiet(");
		text.ShouldContain("is { } __f");
		text.ShouldContain("__f.Format(");
		text.ShouldContain(".Describe()");
	}

	[Test]
	[Arguments("""<TextBlock Text="{x:Bind Missing(ViewModel.Caption)}" />""", "VYSARA029")]             // the view has no such method
	[Arguments("""<TextBlock Text="{x:Bind ViewModel.Caption.Missing()}" />""", "VYSARA029")]             // nor does what the path reaches
	[Arguments("""<TextBlock Text="{x:Bind Nowhere.Format(ViewModel.Caption)}" />""", "VYSARA008")]      // a path that reaches nothing
	[Arguments("""<TextBlock Text="{x:Bind Shout(ViewModel.Caption), Mode=TwoWay}" />""", "VYSARA028")] // nothing to write back to
	public void A_function_that_does_not_resolve_is_reported(string body, string id) =>
		XamlGeneratorHarness.Run(View(body), CodeBehind).DiagnosticIds().ShouldBe([id]);
}
