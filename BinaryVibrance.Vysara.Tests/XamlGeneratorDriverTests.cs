using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// Generator correctness tests driven through <see cref="XamlGeneratorHarness"/> (a real
/// <see cref="Microsoft.CodeAnalysis.CSharp.CSharpGeneratorDriver"/>): invalid-input diagnostics and incremental
/// caching that the build-time analyzer path can't reach. Happy-path generation is covered by
/// <see cref="XamlGeneratorTests"/> / <see cref="XamlBindingTests"/> against committed views.
/// </summary>
public sealed class XamlGeneratorDriverTests
{
	[Test]
	public void Valid_xaml_generates_a_partial_with_named_fields_and_no_diagnostics()
	{
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
						xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
						x:Class="Demo.MyView" Orientation="Vertical">
				<TextBlock x:Name="Title" Text="Hi" FontSize="24" />
			</StackPanel>
			""";

		var result = XamlGeneratorHarness.Run(xaml, "namespace Demo { internal partial class MyView {} }");

		result.Diagnostics.ShouldBeEmpty();
		var gen = result.AllGeneratedText();
		gen.ShouldContain("partial class MyView");
		gen.ShouldContain("Title");
	}

	[Test]
	public void Output_is_cached_when_an_unrelated_compilation_change_leaves_it_identical()
	{
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
						xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
						x:Class="Demo.MyView" Orientation="Vertical">
				<TextBlock x:Name="Title" Text="Hi" />
			</StackPanel>
			""";
		var (driver, compilation) = XamlGeneratorHarness.Create(xaml, "namespace Demo { internal partial class MyView {} }");

		driver = driver.RunGenerators(compilation);
		// An edit elsewhere in the compilation that does not change the view's generated output.
		var changed = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("namespace Other { class Unrelated { } }"));
		driver = driver.RunGenerators(changed);

		// The value-equatable result short-circuits the re-emit: the tracked step recomputes (the compilation
		// changed) but its equal output is reported Unchanged, never Modified/New — i.e. nothing is re-emitted.
		var steps = driver.GetRunResult().Results[0].TrackedSteps["XamlGenerate"];
		var reasons = steps.SelectMany(s => s.Outputs).Select(o => o.Reason).ToArray();
		reasons.ShouldNotBeEmpty();
		reasons.ShouldAllBe(r => r == IncrementalStepRunReason.Unchanged || r == IncrementalStepRunReason.Cached);
	}

	[Test]
	public void A_member_type_change_regenerates_and_a_body_only_edit_does_not()
	{
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
						xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
						x:Class="Demo.MyView">
				<TextBlock x:Name="Title" Text="{x:Bind Caption}" />
			</StackPanel>
			""";
		static string CodeBehind(string type, string value) =>
			$$"""namespace Demo { internal partial class MyView { public {{type}} Caption => {{value}}; } }""";
		static IncrementalStepRunReason[] Reasons(GeneratorDriver d) =>
			[.. d.GetRunResult().Results[0].TrackedSteps["XamlGenerate"].SelectMany(s => s.Outputs).Select(o => o.Reason)];

		var (driver, compilation) = XamlGeneratorHarness.Create(xaml, CodeBehind("string", "\"a\""));
		driver = driver.RunGenerators(compilation);
		driver.GetRunResult().Diagnostics.ShouldBeEmpty();

		// Same member surface: the generate step is skipped outright.
		var bodyEdit = compilation.ReplaceSyntaxTree(compilation.SyntaxTrees.Single(), CSharpSyntaxTree.ParseText(CodeBehind("string", "\"b\"")));
		driver = driver.RunGenerators(bodyEdit);
		Reasons(driver).ShouldAllBe(r => r == IncrementalStepRunReason.Cached);

		// The bound member's type changes, so the binding must be checked again: a cached result would miss the mismatch.
		var typeEdit = bodyEdit.ReplaceSyntaxTree(bodyEdit.SyntaxTrees.Single(), CSharpSyntaxTree.ParseText(CodeBehind("int", "1")));
		driver = driver.RunGenerators(typeEdit);
		Reasons(driver).ShouldContain(IncrementalStepRunReason.Modified);
		driver.GetRunResult().DiagnosticIds().ShouldBe(["VYSARA009"]);
	}

	/// <summary>What a view generates, and what its errors say, turns on whether a class it names is partial, as a view's is, and
	/// whether it is sealed, so an edit to either leaves nothing of the last run.</summary>
	[Test]
	[Arguments("<StackPanel {0}><local:Card /></StackPanel>", "public class Card { }", "public partial class Card { }")]
	[Arguments("<local:Card {0} />", "public sealed class Card : BinaryVibrance.Vysara.Controls.ContentControl { }", "public class Card : BinaryVibrance.Vysara.Controls.ContentControl { }")]
	public void Making_a_class_partial_or_unsealing_it_regenerates_a_view_that_names_it(string xaml, string before, string after)
	{
		xaml = string.Format(xaml, "xmlns=\"https://github.com/AtomicBlom/Vysara/ui\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:local=\"using:Demo\" x:Class=\"Demo.MyView\"");
		static string CodeBehind(string card) => $"namespace Demo {{ internal partial class MyView {{ }} {card} }}";
		static string Output(GeneratorDriverRunResult result) => string.Join("\n", [result.AllGeneratedText(), .. result.Diagnostics.Select(d => d.GetMessage())]);

		var (driver, compilation) = XamlGeneratorHarness.Create(xaml, CodeBehind(before));
		driver = driver.RunGenerators(compilation);
		var old = Output(driver.GetRunResult());
		driver = driver.RunGenerators(compilation.ReplaceSyntaxTree(compilation.SyntaxTrees.Single(), CSharpSyntaxTree.ParseText(CodeBehind(after))));

		Output(driver.GetRunResult()).ShouldBe(Output(XamlGeneratorHarness.Run(xaml, CodeBehind(after))));
		Output(driver.GetRunResult()).ShouldNotBe(old);
	}

	/// <summary>The generated code reaches the view's private members (a function may call a private method, a path read a
	/// private property), so renaming one runs the generator again, which reports what no longer resolves, rather than
	/// leaving a cached helper that calls a name the view no longer has. A body edit still re-runs nothing.</summary>
	[Test]
	public void Renaming_a_private_member_the_view_binds_is_reported_and_a_body_only_edit_regenerates_nothing()
	{
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
						xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
						x:Class="Demo.MyView">
				<TextBlock Text="{x:Bind Shout(Caption)}" />
				<TextBlock Text="{x:Bind Secret}" />
			</StackPanel>
			""";
		static string CodeBehind(string shout, string secret, string body) =>
			$$"""namespace Demo { internal partial class MyView { public string Caption => "a"; private string {{shout}}(string t) => {{body}}; private string {{secret}} => "s"; } }""";
		static IncrementalStepRunReason[] Reasons(GeneratorDriver d) =>
			[.. d.GetRunResult().Results[0].TrackedSteps["XamlGenerate"].SelectMany(s => s.Outputs).Select(o => o.Reason)];
		static Compilation Edit(Compilation c, string code) => c.ReplaceSyntaxTree(c.SyntaxTrees.Single(), CSharpSyntaxTree.ParseText(code));

		var (driver, compilation) = XamlGeneratorHarness.Create(xaml, CodeBehind("Shout", "Secret", "t"));
		driver = driver.RunGenerators(compilation);
		driver.GetRunResult().Diagnostics.ShouldBeEmpty();

		var bodyEdit = Edit(compilation, CodeBehind("Shout", "Secret", "t + t"));
		driver = driver.RunGenerators(bodyEdit);
		Reasons(driver).ShouldAllBe(r => r == IncrementalStepRunReason.Cached);

		driver = driver.RunGenerators(Edit(bodyEdit, CodeBehind("Yell", "Secret", "t")));
		Reasons(driver).ShouldContain(IncrementalStepRunReason.Modified);
		driver.GetRunResult().DiagnosticIds().ShouldBe(["VYSARA029"]);

		driver = driver.RunGenerators(Edit(bodyEdit, CodeBehind("Shout", "Hidden", "t")));
		driver.GetRunResult().DiagnosticIds().ShouldBe(["VYSARA008"]);
	}

	[Test]
	public void Same_short_class_name_in_different_namespaces_does_not_collide()
	{
		static string View(string fqClass) => $"""
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
						xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
						x:Class="{fqClass}" Orientation="Vertical" />
			""";

		// Two views whose short class name is identical (A.MainView vs B.MainView): a short-name hint
		// ("MainView.g.cs") would be emitted twice and crash the compilation; the fully-qualified hint must not.
		var result = XamlGeneratorHarness.RunMany(
			[("A.xaml", View("A.MainView")), ("B.xaml", View("B.MainView"))],
			"namespace A { internal partial class MainView { } } namespace B { internal partial class MainView { } }");

		result.Diagnostics.ShouldBeEmpty();
		var hints = result.HintNames();
		hints.Length.ShouldBe(2);
		hints.Distinct().Count().ShouldBe(2);
	}

	// A valid Vysara view (StackPanel root) wrapping the given body / extra root attributes.
	private static string Wrap(string body, string rootAttrs = "") => $"""
		<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
					xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
					x:Class="Demo.V" {rootAttrs}>
			{body}
		</StackPanel>
		""";

	[Test]
	public void Invalid_x_Name_is_diagnosed_and_not_emitted_as_a_broken_identifier()
	{
		// 'event' is a C# keyword; emitting it verbatim as a field name would be uncompilable.
		var result = XamlGeneratorHarness.Run(Wrap("""<TextBlock x:Name="event" Text="hi" />"""));

		result.DiagnosticIds().ShouldContain("VYSARA011");
		var gen = result.AllGeneratedText();
		gen.ShouldContain("partial class V");   // the view still generates (compilable), just without the bad field
		gen.ShouldNotContain("TextBlock event");
	}

	[Test]
	public void Duplicate_x_Name_is_diagnosed()
	{
		var result = XamlGeneratorHarness.Run(Wrap("""
			<TextBlock x:Name="Dup" />
			<TextBlock x:Name="Dup" />
			"""));
		result.DiagnosticIds().ShouldContain("VYSARA011");
	}

	[Test]
	public void x_Name_colliding_with_the_reserved_Root_field_is_diagnosed()
	{
		XamlGeneratorHarness.Run(Wrap("""<TextBlock x:Name="Root" />"""))
			.DiagnosticIds().ShouldContain("VYSARA011");
	}

	[Test]
	public void Invalid_enum_member_is_diagnosed()
	{
		XamlGeneratorHarness.Run(Wrap("", rootAttrs: """Orientation="Sideways" """))
			.DiagnosticIds().ShouldContain("VYSARA012");
	}

	[Test]
	public void Non_numeric_value_for_a_numeric_property_is_diagnosed()
	{
		XamlGeneratorHarness.Run(Wrap("""<TextBlock FontSize="big" />"""))
			.DiagnosticIds().ShouldContain("VYSARA012");
	}

	[Test]
	public void Element_in_a_foreign_namespace_is_reported_unknown()
	{
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
						xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
						xmlns:f="urn:foreign" x:Class="Demo.V">
				<f:Widget />
			</StackPanel>
			""";
		XamlGeneratorHarness.Run(xaml).DiagnosticIds().ShouldContain("VYSARA003");
	}

	[Test]
	public void Unsupported_property_element_is_surfaced_not_silently_dropped()
	{
		// A property element that gives its property no value is an error, never silently dropped.
		var diagnostic = XamlGeneratorHarness.Run(Wrap("<StackPanel.Margin />")).Diagnostics.Single();
		diagnostic.Id.ShouldBe("VYSARA020");
		diagnostic.Severity.ShouldBe(DiagnosticSeverity.Error);
	}

	[Test]
	public void Inline_text_content_is_surfaced_not_silently_dropped()
	{
		XamlGeneratorHarness.Run(Wrap("<TextBlock>Hello</TextBlock>"))
			.DiagnosticIds().ShouldContain("VYSARA013");
	}

	[Test]
	public void Diagnostic_span_covers_the_offending_attribute_token_not_a_zero_length_caret()
	{
		const string xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
						xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
						x:Class="Demo.V">
				<TextBlock x:Name="event" Text="hi" />
			</StackPanel>
			""";

		var diag = XamlGeneratorHarness.Run(xaml).Diagnostics.Single(d => d.Id == "VYSARA011");

		// The squiggle must span the whole `x:Name="event"` attribute, not collapse to a zero-width caret. The
		// diagnostic points at an external file (the XAML), so assert the character range rather than a syntax tree.
		const string token = """x:Name="event" """;
		var line = diag.Location.GetLineSpan();
		diag.Location.SourceSpan.Length.ShouldBe(token.TrimEnd().Length);
		(line.EndLinePosition.Character - line.StartLinePosition.Character).ShouldBe(token.TrimEnd().Length);
		line.StartLinePosition.Line.ShouldBe(3); // fourth line (zero-based): the <TextBlock … /> row
	}
}
