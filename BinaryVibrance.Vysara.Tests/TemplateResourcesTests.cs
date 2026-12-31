using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Drawing;
using BinaryVibrance.Vysara.Media;
using BinaryVibrance.Vysara.Tests.Sample;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// End to end over the build-time-generated <c>Sample/TemplateResourcesView.xaml</c>: a {StaticResource} in a DataTemplate
/// or an ItemsPanelTemplate finds the resources of the elements the template is written inside, innermost first, as WinUI's
/// does, whenever its rows are built and wherever they are shown.
/// </summary>
public sealed class TemplateResourcesTests
{
	private static readonly HdrColor Paper = HdrColor.FromRgb(0xFF, 0xFF, 0xFF);
	private static readonly HdrColor Ink = HdrColor.FromRgb(0x33, 0x66, 0xCC); // the panel's, not the root's

	private static TemplateResourcesView Live()
	{
		var view = new TemplateResourcesView();
		var root = new UIRoot(new DrawListId(0)) { Content = view };
		root.LayoutPass(new Size(400f, 400f));
		return view;
	}

	// The one row `list` shows.
	private static UIElement Row(ItemsControl list) => list.ItemsHost.ShouldNotBeNull().Children[0];

	private static IEnumerable<UIElement> Children(UIElement row)
	{
		var children = ((Panel)row).Children;
		return Enumerable.Range(0, children.Count).Select(i => children[i]);
	}

	private static HdrColor?[] Backgrounds(UIElement row) =>
		[.. Children(row).OfType<Border>().Select(static b => (b.Background as SolidColorBrush)?.Color)];

	[Test]
	public void A_row_built_once_the_view_is_live_finds_the_resources_above_its_template()
	{
		var row = Row(Live().Deferred);

		Backgrounds(row).ShouldBe([Ink, Paper]);
		Children(row).OfType<TextBlock>().Single().FontSize.ShouldBe(21f);
	}

	[Test]
	public void A_row_built_while_the_view_is_being_built_finds_the_resources_above_its_template()
	{
		var row = Row(new TemplateResourcesView().Early);

		Backgrounds(row).ShouldBe([Ink, Paper]);
		Children(row).OfType<TextBlock>().Single().FontSize.ShouldBe(21f);
	}

	[Test]
	public void An_items_panel_finds_the_resources_above_its_template()
	{
		new TemplateResourcesView().Early.ItemsHost.ShouldNotBeNull().Background.SolidColor().ShouldBe(Ink);
	}

	[Test]
	public void A_template_in_a_template_finds_the_resources_of_its_row_and_of_the_view()
	{
		var row = (StackPanel)Row(Live().Nested);

		Backgrounds(Row((ItemsControl)row.Children[0])).ShouldBe([HdrColor.FromRgb(0xCC, 0x33, 0x33), Ink, Paper]);
	}

	[Test]
	public void A_template_finds_resources_written_after_it_on_the_element_it_is_set_on()
	{
		((Border)Row(Live().After)).Background.SolidColor().ShouldBe(HdrColor.FromRgb(0x33, 0xCC, 0x66));
	}

	/// <summary>The row is shown inside a frame whose own template has an Ink, which the row's template isn't written
	/// inside.</summary>
	[Test]
	public void A_template_finds_what_is_above_it_in_the_markup_not_where_its_rows_are_shown()
	{
		((Border)Row(Live().Inside)).Background.SolidColor().ShouldBe(Ink);
	}

	[Test]
	public void A_template_in_a_control_template_finds_its_resources_and_those_above_the_control()
	{
		var list = (ItemsControl)((StackPanel)Live().Templated.GetTemplateRoot()!).Children[0];

		Backgrounds(Row(list)).ShouldBe([HdrColor.FromRgb(0xCC, 0x99, 0x33), Ink, Paper]);
	}
}
