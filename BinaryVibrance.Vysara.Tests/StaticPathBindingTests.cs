using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Drawing;
using BinaryVibrance.Vysara.Tests.Sample;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// <c>{x:Bind}</c> paths that start at a static member of a type named through its xmlns prefix, as WinUI's do
/// (<c>{x:Bind local:Settings.Current.Name}</c>): a constant, a static field's members, a static property's object followed
/// OneWay and written TwoWay, a function's argument, and the same in a template, which needs no item to read them. The
/// static member itself has no change notice to follow, as in WinUI; what it holds does. A type that doesn't resolve, a
/// member that isn't static or the view can't read, and a path that runs out are reported.
/// </summary>
[NotInParallel(nameof(StaticSettings))] // the views share StaticSettings.Current, whose name these tests change
public sealed class StaticPathBindingTests
{
	private static (StaticPathView View, UIRoot Root) Live()
	{
		StaticSettings.Current.Name = "Ada";
		var view = new StaticPathView();
		var root = new UIRoot(new DrawListId(0)) { Content = view.Root };
		return (view, root);
	}

	// The realized row's two texts: the constant, and the profile's name.
	private static (TextBlock Title, TextBlock Name) Row(StaticPathView view)
	{
		var row = (StackPanel)view.Rows.ItemsHost!.Children[0];
		return ((TextBlock)row.Children[0], (TextBlock)row.Children[1]);
	}

	[Test]
	public void A_static_path_reads_from_its_type()
	{
		var (view, _) = Live();

		view.Heading.Text.ShouldBe("Settings");
		view.Gain.Minimum.ShouldBe(0.25d);
		view.Gain.Maximum.ShouldBe(4d);
		Row(view).Title.Text.ShouldBe("Settings");
	}

	[Test]
	public void OneWay_follows_the_object_a_static_member_holds()
	{
		var (view, _) = Live();
		view.Profile.Text.ShouldBe("Ada");
		view.Shouted.Text.ShouldBe("ADA");
		Row(view).Name.Text.ShouldBe("Ada");

		StaticSettings.Current.Name = "Grace";
		view.Profile.Text.ShouldBe("Grace");
		view.Shouted.Text.ShouldBe("GRACE");
		view.Editor.Text.ShouldBe("Grace");
		Row(view).Name.Text.ShouldBe("Grace");
	}

	[Test]
	public void TwoWay_writes_back_through_a_static_member()
	{
		var (view, _) = Live();
		view.Editor.Text.ShouldBe("Ada");

		view.Editor.Text = "Hedy";
		StaticSettings.Current.Name.ShouldBe("Hedy");
		view.Profile.Text.ShouldBe("Hedy");
	}

	// --- Generator ---

	private const string CodeBehind = """
		namespace Demo
		{
			public partial class V
			{
				public System.Collections.Generic.List<string> Names { get; } = new();
			}
			public class Basis
			{
				public static readonly string Inherited = "base";
			}
			public sealed class Settings : Basis
			{
				public const string Title = "Settings";
				public static readonly (double Least, double Most) Range = (1d, 2d);
				public static Profile Current { get; } = new();
				public static float Volume { get; set; }
				public static string Shout(string name) => name;
				public string Instance { get; } = "";
				private static string Hidden => "";
			}
			public sealed class Profile : System.ComponentModel.INotifyPropertyChanged
			{
				public string Name { get; set; } = "";
				public float Level { get; set; }
				public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
			}
		}
		""";

	private static string View(string body) => $$"""
		<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
		            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
		            xmlns:local="using:Demo"
		            x:Class="Demo.V">
		  {{body}}
		</StackPanel>
		""";

	[Test]
	[Arguments("""<TextBlock Text="{x:Bind local:Settings.Title}" />""", ".Text = (global::Demo.Settings.Title) ?? string.Empty;")]
	[Arguments("""<Slider Minimum="{x:Bind local:Settings.Range.Least}" />""", ".Minimum = global::Demo.Settings.Range.Least;")]
	[Arguments("""<TextBlock Text="{x:Bind local:Settings.Current.Name}" />""", ".Text = (global::Demo.Settings.Current?.Name) ?? string.Empty;")]
	[Arguments("""<TextBlock Text="{x:Bind local:Settings.Inherited}" />""", ".Text = (global::Demo.Settings.Inherited) ?? string.Empty;")]  // declared on a base
	[Arguments("""<TextBlock Text="{x:Bind local:Settings.Shout(local:Settings.Current.Name)}" />""", "global::Demo.Settings.Shout(__a0.Name)")]
	[Arguments("""<Slider Value="{x:Bind local:Settings.Volume, Mode=TwoWay}" />""", "global::Demo.Settings.Volume = (float)(")]
	[Arguments("""<Slider Value="{x:Bind local:Settings.Current.Level, Mode=TwoWay}" />""", "if (global::Demo.Settings.Current is { } __o) __o.Level = (float)(")]
	public void A_static_path_is_read_from_its_type_fully_qualified(string body, string read)
	{
		var xaml = View(body);
		var result = XamlGeneratorHarness.Run(xaml, CodeBehind);

		result.DiagnosticIds().ShouldBeEmpty();
		result.AllGeneratedText().ShouldContain(read);
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind).ShouldBeEmpty();
	}

	[Test]
	public void OneWay_tracks_the_object_a_static_member_holds()
	{
		var xaml = View("""<TextBlock Text="{x:Bind local:Settings.Current.Name, Mode=OneWay}" />""");
		var result = XamlGeneratorHarness.Run(xaml, CodeBehind);

		result.DiagnosticIds().ShouldBeEmpty();
		result.AllGeneratedText().ShouldContain("Track(global::Demo.Settings.Current);");
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind).ShouldBeEmpty();
	}

	[Test]
	public void A_static_path_in_a_template_needs_no_item_type()
	{
		var xaml = View("""<ItemsControl ItemsSource="{x:Bind Names}"><ItemsControl.ItemTemplate><DataTemplate><TextBlock Text="{x:Bind local:Settings.Title}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""");

		XamlGeneratorHarness.Run(xaml, CodeBehind).DiagnosticIds().ShouldBeEmpty();
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind).ShouldBeEmpty();
	}

	[Test]
	[Arguments("local:Nope.Title", "VYSARA030")]             // no such type
	[Arguments("nope:Settings.Title", "VYSARA030")]          // no such prefix
	[Arguments("local:Settings", "VYSARA030")]               // a type, with no member
	[Arguments("local:Settings.Instance", "VYSARA030")]      // not static
	[Arguments("local:Settings.Hidden", "VYSARA030")]        // not one the view can read
	[Arguments("local:Settings.Nope", "VYSARA008")]          // no such member
	[Arguments("local:Settings.Range.Nope", "VYSARA008")]    // the path runs out
	[Arguments("local:Settings.Title, Mode=TwoWay", "VYSARA028")] // a constant can't be written back
	[Arguments("local:Settings.Range.Least", "VYSARA009")]   // a double for a string
	public void A_bad_static_path_diagnoses(string bind, string id) =>
		XamlGeneratorHarness.Run(View($$"""<TextBlock Text="{x:Bind {{bind}}}" />"""), CodeBehind).DiagnosticIds().ShouldBe([id]);

	[Test]
	public void A_member_that_is_not_static_says_so()
	{
		var diagnostic = XamlGeneratorHarness.Run(View("""<TextBlock Text="{x:Bind local:Settings.Instance}" />"""), CodeBehind)
			.Diagnostics.ShouldHaveSingleItem();
		diagnostic.GetMessage().ShouldContain("'Instance' is not a static member of Demo.Settings");
	}

	[Test]
	public void An_unresolved_static_path_names_the_type_it_was_looked_up_on()
	{
		var diagnostic = XamlGeneratorHarness.Run(View("""<TextBlock Text="{x:Bind local:Settings.Range.Nope}" />"""), CodeBehind)
			.Diagnostics.ShouldHaveSingleItem();
		diagnostic.GetMessage().ShouldBe("x:Bind path 'local:Settings.Range.Nope' could not be resolved on 'Demo.Settings'");
	}
}
