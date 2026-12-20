using System.Runtime.CompilerServices;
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

		text.ShouldContain("TrackProperty(_root.Search, global::BinaryVibrance.Vysara.Controls.TextBox.TextProperty, _onValueChanged_0 ??= OnValueChanged_0);");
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

	/// <summary>A path through an object of the built-in look (a GridSplitter's brush, which every splitter shares, on any UI
	/// thread) keeps no callback on it: that object never changes, and a callback on it would keep every view that ever
	/// showed one alive.</summary>
	[Test]
	public void A_path_through_a_shared_built_in_brush_keeps_no_view_alive()
	{
		var shown = Enumerable.Range(0, 3).Select(static _ => ShowAndRemove()).ToList();

		GC.Collect();
		GC.WaitForPendingFinalizers();
		GC.Collect();

		shown.ShouldAllBe(static view => !view.IsAlive);
	}

	// A WinUiFollowView shown and then taken out of its tree, as a weak reference: its OneWay bindings still follow what
	// they read, so only something they registered with could keep it alive.
	[MethodImpl(MethodImplOptions.NoInlining)]
	private static WeakReference ShowAndRemove()
	{
		var view = new WinUiFollowView();
		var root = new UIRoot(new DrawListId(0)) { Content = view.Root };
		view.Split.Background.ShouldNotBeNull().IsSealed.ShouldBeTrue();
		view.SplitShade.Opacity.ShouldBe(view.Split.Background!.Opacity);
		root.Content = null;
		return new WeakReference(view);
	}

	/// <summary>A followed dependency property updates the bindings that show it and nothing else, and allocates nothing,
	/// even where its name is one a path reads through elsewhere (Source.Height beside ViewModel.Height.Name), which would
	/// otherwise rewire every binding on each change of an animated value.</summary>
	[Test]
	public void Following_a_dependency_property_allocates_nothing_per_change()
	{
		var view = new WinUiFollowView();
		_ = new UIRoot(new DrawListId(0)) { Content = view.Root };
		view.HeightName.Text.ShouldBe("tall");

		var height = 10f;
		Allocations.ShouldAllocateNothing(() =>
		{
			for (var i = 0; i < 100; i++)
				view.Source.Height = height = height == 10f ? 11f : 10f;
		});
		view.Follower.Height.ShouldBe(view.Source.Height);
	}

	[Test]
	public void Each_followed_dependency_property_has_a_callback_of_its_own()
	{
		var text = Generated(View("""
			<TextBox x:Name="Search" />
			<TextBlock Text="{x:Bind Search.Text, Mode=OneWay}" />
			<TextBlock Text="{x:Bind Search.Text, Mode=OneWay}" />
			<TextBlock Text="{x:Bind ViewModel.Caption, Mode=OneWay}" />
			"""));

		text.ShouldContain("TrackProperty(_root.Search, global::BinaryVibrance.Vysara.Controls.TextBox.TextProperty, _onValueChanged_0 ??= OnValueChanged_0);");
		text.ShouldContain("private void OnValueChanged_0(global::BinaryVibrance.Vysara.DependencyObject sender, global::BinaryVibrance.Vysara.DependencyProperty property)");
		text.ShouldNotContain("case \"Text\"");     // a dependency property is no PropertyChanged name
		text.ShouldContain("case \"Caption\"");
	}

	/// <summary>A view with bindings keeps them in a member named Bindings, as WinUI's does. A member of that name the view
	/// already has, an element's x:Name, one its code-behind declares or one it inherits, is VYSARA032 where it is written,
	/// and the view's bindings are left out, so no C# error in generated code stands beside the report.</summary>
	[Test]
	public void A_member_named_Bindings_is_VYSARA032_where_it_is_written()
	{
		const string caption = """<TextBlock Text="{x:Bind ViewModel.Caption}" />""";
		var declared = CodeBehind.Replace("public Vm ViewModel { get; } = new();", "public Vm ViewModel { get; } = new(); public int Bindings => 1;");
		var inherited = CodeBehind.Replace("public partial class V", "public class Base : BinaryVibrance.Vysara.Controls.ContentControl { protected object? Bindings { get; set; } }\n\tpublic partial class V");
		var onBase = $$"""
			<local:Base xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            xmlns:local="using:Demo"
			            x:Class="Demo.V">
				{{caption}}
			</local:Base>
			""";

		ShouldReportBindingsTaken(View("""<TextBlock x:Name="Bindings" Text="{x:Bind ViewModel.Caption}" />"""), CodeBehind, "x:Name=\"Bindings\" takes the name Bindings", "x:Name=\"Bindings\"");
		ShouldReportBindingsTaken(View(caption), declared, "The member Bindings that Demo.V declares", "x:Class=\"Demo.V\"");
		ShouldReportBindingsTaken(onBase, inherited, "The member Bindings that Demo.V inherits from Demo.Base", "x:Class=\"Demo.V\"");

		// A view with no bindings gives no member that name.
		Generated(View("""<TextBlock x:Name="Bindings" Text="plain" />"""));
	}

	private static void ShouldReportBindingsTaken(string xaml, string codeBehind, string message, string at)
	{
		var result = XamlGeneratorHarness.Run(xaml, codeBehind);
		var diagnostic = result.Diagnostics.ShouldHaveSingleItem();
		diagnostic.Id.ShouldBe("VYSARA032");
		diagnostic.GetMessage().ShouldContain(message);
		At(diagnostic, xaml).ShouldStartWith(at);
		result.AllGeneratedText().ShouldNotContain("_Bindings Bindings");
		XamlGeneratorHarness.CompileErrors(xaml, codeBehind).ShouldBeEmpty();
	}

	/// <summary>What a OneWay or TwoWay path can't follow is VYSARA025 at the binding, where WinUI's x:Bind would read it once
	/// without a word: a value an element gives through a member that is no dependency property, and a dependency property
	/// whose field the view can't reach. Read once (OneTime) it binds; the view's own members, which its code-behind reads
	/// again with Bindings.Update(), bind OneWay as before.</summary>
	[Test]
	public void A_path_that_cant_be_followed_is_VYSARA025_at_the_binding()
	{
		var gauge = CodeBehind.Replace("public sealed class Item", """
			public sealed class Gauge : BinaryVibrance.Vysara.DependencyObject
			{
				private static readonly BinaryVibrance.Vysara.DependencyProperty<Gauge, float> LevelProperty =
					BinaryVibrance.Vysara.DependencyProperty.Register(nameof(Level), new BinaryVibrance.Vysara.PropertyMetadata<Gauge, float>());
				public float Level { get => GetValue(LevelProperty); set => SetValue(LevelProperty, value); }
			}
			public sealed class Holder { public Gauge Gauge { get; } = new(); }
			public sealed class Item
			""").Replace("public Vm ViewModel { get; } = new();", "public Vm ViewModel { get; } = new(); public Holder Held { get; } = new(); public string Title { get; set; } = \"\";");
		var offset = View("""<ScrollViewer x:Name="Scroller" /><Border Width="{x:Bind Scroller.VerticalOffset, Mode=OneWay}" />""");
		var level = View("""<Border Width="{x:Bind Held.Gauge.Level, Mode=OneWay}" />""");

		var clr = XamlGeneratorHarness.Run(offset, gauge).Diagnostics.ShouldHaveSingleItem();
		clr.Id.ShouldBe("VYSARA025");
		clr.GetMessage().ShouldContain("Following ScrollViewer.VerticalOffset, which is no dependency property, with Mode=OneWay");
		At(clr, offset).ShouldStartWith("Width=\"{x:Bind Scroller.VerticalOffset, Mode=OneWay}\"");

		var hidden = XamlGeneratorHarness.Run(level, gauge).Diagnostics.ShouldHaveSingleItem();
		hidden.Id.ShouldBe("VYSARA025");
		hidden.GetMessage().ShouldContain("Demo.Gauge.LevelProperty is private");
		At(hidden, level).ShouldStartWith("Width=\"{x:Bind Held.Gauge.Level, Mode=OneWay}\"");

		XamlGeneratorHarness.Run(offset.Replace(", Mode=OneWay", ""), gauge).DiagnosticIds().ShouldBeEmpty();
		XamlGeneratorHarness.Run(View("""<TextBlock Text="{x:Bind Title, Mode=OneWay}" />"""), gauge).DiagnosticIds().ShouldBeEmpty();
	}

	/// <summary>A protected dependency property of the view's root type is one the view inherits, so its bindings follow it
	/// through another element of that type, though the view takes that type as its base only in the generated partial.</summary>
	[Test]
	public void A_protected_dependency_property_the_view_inherits_is_followed()
	{
		var dial = CodeBehind.Replace("public sealed class Item", """
			public class Dial : BinaryVibrance.Vysara.Controls.ContentControl
			{
				protected static readonly BinaryVibrance.Vysara.DependencyProperty<Dial, float> TurnProperty =
					BinaryVibrance.Vysara.DependencyProperty.Register(nameof(Turn), new BinaryVibrance.Vysara.PropertyMetadata<Dial, float>());
				public float Turn { get => GetValue(TurnProperty); set => SetValue(TurnProperty, value); }
			}
			public sealed class Item
			""");
		var xaml = """
			<local:Dial xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            xmlns:local="using:Demo"
			            x:Class="Demo.V">
				<StackPanel><local:Dial x:Name="Other" /><Border Width="{x:Bind Other.Turn, Mode=OneWay}" /></StackPanel>
			</local:Dial>
			""";

		var result = XamlGeneratorHarness.Run(xaml, dial);
		result.DiagnosticIds().ShouldBeEmpty();
		result.AllGeneratedText().ShouldContain("TrackProperty(_root.Other, global::Demo.Dial.TurnProperty, _onValueChanged_0 ??= OnValueChanged_0);");
		XamlGeneratorHarness.CompileErrors(xaml, dial).ShouldBeEmpty();
	}

	/// <summary>A function on what a path reaches through an interface may be a method every object has, as ToString.</summary>
	[Test]
	public void A_function_on_an_interface_may_be_a_method_of_object()
	{
		var named = CodeBehind.Replace("public Vm ViewModel { get; } = new();", "public Vm ViewModel { get; } = new(); public System.IComparable Rank { get; } = 3;");

		XamlGeneratorHarness.Run(View("""<TextBlock Text="{x:Bind Rank.ToString()}" />"""), named).DiagnosticIds().ShouldBeEmpty();
	}

	// The markup from where a diagnostic points, its line and column in Test.xaml, to the end of that line.
	private static string At(Microsoft.CodeAnalysis.Diagnostic diagnostic, string xaml)
	{
		var span = diagnostic.Location.GetLineSpan();
		span.Path.ShouldBe("Test.xaml");
		return xaml.Split('\n')[span.StartLinePosition.Line][span.StartLinePosition.Character..];
	}
}
