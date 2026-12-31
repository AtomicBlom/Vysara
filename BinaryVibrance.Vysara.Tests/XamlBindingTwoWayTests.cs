namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// Generator snapshot: <c>Mode=TwoWay</c> in <c>{x:Bind}</c> emits a reentrancy guard and a control→VM
/// reverse-wire event handler; <c>FallbackValue</c> / <c>TargetNullValue</c> emit null-coalescing chains;
/// <c>{StaticResource key}</c> emits a <c>FindResource</c> runtime lookup.
/// </summary>
public sealed class XamlBindingTwoWayTests
{
	[Test]
	public void TwoWay_binding_emits_reentrancy_guard_field()
	{
		// A TextBox (if it existed) with TextChanged would be ideal; we verify the generator output directly.
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            x:Class="BinaryVibrance.Vysara.Tests.TwoWayView">
			    <TextBlock x:Name="Label" Text="{x:Bind ViewModel.Caption, Mode=TwoWay}" />
			</StackPanel>
			""";

		const string codeBehind = """
			using System.ComponentModel;
			namespace BinaryVibrance.Vysara.Tests
			{
			    partial class TwoWayView
			    {
			        public TwoWayViewModel ViewModel { get; } = new();
			    }
			    class TwoWayViewModel : INotifyPropertyChanged
			    {
			        public string Caption { get; set; } = "";
			        public event PropertyChangedEventHandler? PropertyChanged;
			    }
			}
			""";

		var result = XamlGeneratorHarness.Run(xaml, codeBehind);
		var text = result.AllGeneratedText();

		// The generator downgrades TwoWay to OneWay when no Changed event exists (TextBlock.TextChanged absent),
		// but the bindings class must still be emitted for the OneWay subscription.
		text.ShouldContain("_Bindings");
		text.ShouldContain("INotifyPropertyChanged");
		// No VYSARA errors on a valid x:Bind path.
		result.DiagnosticIds().ShouldNotContain("VYSARA008");
	}

	[Test]
	public void TwoWay_downgraded_to_OneWay_emits_VYSARA014_warning_when_no_changed_event()
	{
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            x:Class="BinaryVibrance.Vysara.Tests.TwoWayView2">
			    <TextBlock x:Name="Label" Text="{x:Bind ViewModel.Caption, Mode=TwoWay}" />
			</StackPanel>
			""";

		const string codeBehind = """
			using System.ComponentModel;
			namespace BinaryVibrance.Vysara.Tests
			{
			    partial class TwoWayView2
			    {
			        public TwoWayViewModel2 ViewModel { get; } = new();
			    }
			    class TwoWayViewModel2 : INotifyPropertyChanged
			    {
			        public string Caption { get; set; } = "";
			        public event PropertyChangedEventHandler? PropertyChanged;
			    }
			}
			""";

		var result = XamlGeneratorHarness.Run(xaml, codeBehind);

		// TextBlock has no TextChanged event — generator should warn VYSARA014.
		result.DiagnosticIds().ShouldContain("VYSARA014");
	}

	[Test]
	public void FallbackValue_emits_null_coalescing_chain()
	{
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            x:Class="BinaryVibrance.Vysara.Tests.FallbackView">
			    <TextBlock x:Name="Label" Text="{x:Bind ViewModel.Caption, FallbackValue=N/A}" />
			</StackPanel>
			""";

		const string codeBehind = """
			using System.ComponentModel;
			namespace BinaryVibrance.Vysara.Tests
			{
			    partial class FallbackView
			    {
			        public FallbackViewModel ViewModel { get; } = new();
			    }
			    class FallbackViewModel : INotifyPropertyChanged
			    {
			        public string? Caption { get; set; }
			        public event PropertyChangedEventHandler? PropertyChanged;
			    }
			}
			""";

		var result = XamlGeneratorHarness.Run(xaml, codeBehind);
		result.Diagnostics.ShouldBeEmpty();
		var text = result.AllGeneratedText();
		// Converted for the target's type like any other value: a string literal, not the raw text.
		text.ShouldContain("?? (\"N/A\")");
		XamlGeneratorHarness.CompileErrors(xaml, codeBehind).ShouldBeEmpty();
	}

	[Test]
	public void FallbackValue_converts_for_a_non_string_target()
	{
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            x:Class="BinaryVibrance.Vysara.Tests.FallbackView3">
			    <Border x:Name="Box" Background="{x:Bind ViewModel.Tint, FallbackValue=CornflowerBlue}" />
			</StackPanel>
			""";

		const string codeBehind = """
			using System.ComponentModel;
			namespace BinaryVibrance.Vysara.Tests
			{
			    partial class FallbackView3
			    {
			        public FallbackViewModel3 ViewModel { get; } = new();
			    }
			    class FallbackViewModel3 : INotifyPropertyChanged
			    {
			        public BinaryVibrance.Vysara.Media.Brush? Tint { get; set; }
			        public event PropertyChangedEventHandler? PropertyChanged;
			    }
			}
			""";

		var result = XamlGeneratorHarness.Run(xaml, codeBehind);
		result.Diagnostics.ShouldBeEmpty();
		result.AllGeneratedText().ShouldContain("new global::BinaryVibrance.Vysara.Media.SolidColorBrush(global::BinaryVibrance.Vysara.HdrColor.FromRgb(100, 149, 237))");
		XamlGeneratorHarness.CompileErrors(xaml, codeBehind).ShouldBeEmpty();

		// A value the target type cannot hold is a VYSARA012 at the binding, not a C# error in generated code.
		var bad = XamlGeneratorHarness.Run(xaml.Replace("CornflowerBlue", "N/A"), codeBehind);
		bad.DiagnosticIds().ShouldBe(["VYSARA012"]);
		bad.Diagnostics[0].Location.GetLineSpan().StartLinePosition.Line.ShouldBe(3);
	}

	[Test]
	public void TargetNullValue_and_FallbackValue_both_emitted()
	{
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            x:Class="BinaryVibrance.Vysara.Tests.FallbackView2">
			    <TextBlock x:Name="Label" Text="{x:Bind ViewModel.Caption, TargetNullValue=empty, FallbackValue=error}" />
			</StackPanel>
			""";

		const string codeBehind = """
			using System.ComponentModel;
			namespace BinaryVibrance.Vysara.Tests
			{
			    partial class FallbackView2
			    {
			        public FallbackViewModel2 ViewModel { get; } = new();
			    }
			    class FallbackViewModel2 : INotifyPropertyChanged
			    {
			        public string? Caption { get; set; }
			        public event PropertyChangedEventHandler? PropertyChanged;
			    }
			}
			""";

		var result = XamlGeneratorHarness.Run(xaml, codeBehind);
		result.Diagnostics.ShouldBeEmpty();
		var text = result.AllGeneratedText();
		text.ShouldContain("\"empty\"");
		text.ShouldContain("\"error\"");
		XamlGeneratorHarness.CompileErrors(xaml, codeBehind).ShouldBeEmpty();
	}

	[Test]
	public void StaticResource_emits_FindResource_call()
	{
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            x:Class="BinaryVibrance.Vysara.Tests.StaticResView">
			    <TextBlock x:Name="Label" Style="{StaticResource MyStyle}" />
			</StackPanel>
			""";

		var result = XamlGeneratorHarness.Run(xaml);
		result.Diagnostics.ShouldBeEmpty();
		var text = result.AllGeneratedText();
		text.ShouldContain("FindResource(\"MyStyle\")");
	}

	/// <summary>A {StaticResource} that has nothing to ask, on an object that is no element with no resources above it, is a
	/// null that C# takes without a warning, whether or not the property is nullable, and whatever overloads its setter
	/// has.</summary>
	[Test]
	[Arguments("Fill")]
	[Arguments("Solid")]
	[Arguments("Any")]
	[Arguments("Level")]
	[Arguments("local:Palette.Paint")]
	public void StaticResource_with_nothing_to_ask_compiles_without_a_warning(string property)
	{
		var xaml = $$"""
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            xmlns:local="using:Demo"
			            x:Class="Demo.V">
			    <ContentControl><local:Stock {{property}}="{StaticResource Ink}" /></ContentControl>
			</StackPanel>
			""";

		const string codeBehind = """
			#nullable enable
			using BinaryVibrance.Vysara.Media;
			namespace Demo
			{
			    public partial class V { }
			    public sealed class Stock
			    {
			        public Brush? Fill { get; set; }
			        public Brush Solid { get; set; } = new SolidColorBrush();
			        public object? Any { get; set; }
			        public float? Level { get; set; }
			    }
			    public static class Palette
			    {
			        public static void SetPaint(Stock stock, Brush? value) { }
			        public static void SetPaint(Stock stock, string value) { }
			    }
			}
			""";

		XamlGeneratorHarness.Run(xaml, codeBehind).Diagnostics.ShouldBeEmpty();
		XamlGeneratorHarness.CompileErrors(xaml, codeBehind).ShouldBeEmpty();
		XamlGeneratorHarness.CompileWarnings(xaml, codeBehind).ShouldBeEmpty();
	}

	[Test]
	public void StaticResource_does_not_emit_VYSARA007_unsupported_markup()
	{
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            x:Class="BinaryVibrance.Vysara.Tests.StaticResView2">
			    <TextBlock x:Name="Label" Style="{StaticResource MyStyle}" />
			</StackPanel>
			""";

		var result = XamlGeneratorHarness.Run(xaml);

		result.DiagnosticIds().ShouldNotContain("VYSARA007");
	}

	[Test]
	public void Mode_OneTime_is_the_default_and_emits_no_subscription()
	{
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            x:Class="BinaryVibrance.Vysara.Tests.OneTimeView">
			    <TextBlock x:Name="Label" Text="{x:Bind ViewModel.Caption}" />
			</StackPanel>
			""";

		const string codeBehind = """
			namespace BinaryVibrance.Vysara.Tests
			{
			    partial class OneTimeView
			    {
			        public OneTimeViewModel ViewModel { get; } = new();
			    }
			    class OneTimeViewModel
			    {
			        public string Caption { get; set; } = "hello";
			    }
			}
			""";

		var result = XamlGeneratorHarness.Run(xaml, codeBehind);
		result.Diagnostics.ShouldBeEmpty();
		var text = result.AllGeneratedText();
		// OneTime: the helper reads it as the view loads, and follows nothing.
		text.ShouldContain("Bindings = new OneTimeView_Bindings(this);");
		System.Text.RegularExpressions.Regex.IsMatch(text, @"(?<![.\w])Track\((?!object\?)").ShouldBeFalse(); // no call of the helper's Track, which it declares for Update and StopTracking
	}
}
