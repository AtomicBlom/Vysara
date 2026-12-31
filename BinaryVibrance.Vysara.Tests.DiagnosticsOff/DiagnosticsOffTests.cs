using System.IO.Pipes;
using System.Numerics;
using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Media;

namespace BinaryVibrance.Vysara.Tests.DiagnosticsOff;

/// <summary>
/// Vysara with <c>BinaryVibrance.Vysara.Diagnostics.Enabled</c> never set, as a game ships: the members that need diagnostics throw,
/// the two that generated code and engine glue call without asking do nothing, a view builds and ticks, and the
/// endpoint never listens.
/// </summary>
public sealed class DiagnosticsOffTests
{
	private static readonly Vector2 Surface = new(200f, 100f);

	[Test]
	public void Diagnostics_are_off()
	{
		Diagnostics.Enabled.ShouldBeFalse();
	}

	[Test]
	public void The_members_that_need_diagnostics_throw()
	{
		var host = new UIHost();

		Should.Throw<InvalidOperationException>(() => Diagnostics.Hosts);
		Should.Throw<InvalidOperationException>(() => Diagnostics.ViewsVersion);
		Should.Throw<InvalidOperationException>(() => Diagnostics.Post(() => { }));
		Should.Throw<InvalidOperationException>(() => Diagnostics.Post(host, () => { }));
		Should.Throw<InvalidOperationException>(() => Diagnostics.ChildrenOf(new Border()));
	}

	/// <summary>Generated code records every element's position without asking first, so with diagnostics off it must cost
	/// nothing and throw nothing.</summary>
	[Test]
	public void A_generated_view_builds_and_ticks()
	{
		var view = new OffView();
		view.InitializeComponent();
		var host = new UIHost();
		host.CreateRoot(UILayer.Default).Root.Content = view.Root;

		host.Tick(0.016, 0f, Surface);
		host.Render();

		view.Title.Text.ShouldBe("Off");
	}

	/// <summary>A style is checked against its base from the two types alone, so it still is, by name, in a trimmed and
	/// AOT-compiled game.</summary>
	[Test]
	public void A_style_based_on_one_for_another_type_throws_naming_both()
	{
		var element = new Style { TargetType = typeof(FrameworkElement) };
		var text = new Style { TargetType = typeof(TextBlock), BasedOn = element };

		var error = Should.Throw<ArgumentException>(() => { _ = new Style { TargetType = typeof(Border), BasedOn = text }; });

		error.Message.ShouldContain("BinaryVibrance.Vysara.Controls.Border");
		error.Message.ShouldContain("BinaryVibrance.Vysara.Controls.TextBlock");
	}

	/// <summary>A view's {x:Bind}s, which reach members and dependency properties through generated code and nothing else,
	/// read, follow and write back as a game ships, with no reflection to trim away.</summary>
	[Test]
	public void A_views_bindings_read_follow_and_write_back()
	{
		var view = new BindOffView();
		var host = new UIHost();
		host.CreateRoot(UILayer.Default).Root.Content = view.Root;
		host.Tick(0.016, 0f, Surface);

		view.Once.Text.ShouldBe("first");
		view.Echo.Text.ShouldBe("SEED");
		view.Volume.Value.ShouldBe(30);
		RowTexts(view.Rows).ShouldBe(["a", "b"]);

		view.ViewModel.Caption = "second";
		view.Search.Text = "typed";
		view.Volume.Value = 70;
		view.ViewModel.Rows[0].Name = "renamed";
		host.Tick(0.016, 0f, Surface);

		view.Once.Text.ShouldBe("first");
		view.Live.Text.ShouldBe("second");
		view.Echo.Text.ShouldBe("TYPED");
		view.ViewModel.Volume.ShouldBe(70);
		RowTexts(view.Rows).ShouldBe(["renamed", "b"]);
	}

	// The text of every TextBlock below an element, in the order the visual tree draws them.
	private static List<string> RowTexts(UIElement element)
	{
		var texts = new List<string>();
		for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
		{
			var child = VisualTreeHelper.GetChild(element, i);
			if (child is TextBlock text)
				texts.Add(text.Text);
			else
				texts.AddRange(RowTexts(child));
		}
		return texts;
	}

	[Test]
	public void Recording_a_source_and_setting_a_frame_source_do_nothing()
	{
		Diagnostics.RecordSource(new Border(), "View.xaml", 1, 1, inTemplate: false);
		Diagnostics.SetFrameSource(null);
	}

	[Test]
	public void Starting_the_endpoint_does_nothing_and_no_pipe_listens()
	{
		DiagnosticsEndpoint.Start().ShouldBeFalse();
		_ = new UIHost();

		using var client = new NamedPipeClientStream(".", $"vysara-diag-{Environment.ProcessId}", PipeDirection.InOut);
		Should.Throw<TimeoutException>(() => client.Connect(TimeSpan.FromMilliseconds(250)));
	}
}
