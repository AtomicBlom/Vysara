using BinaryVibrance.Vysara.Composition;
using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Drawing;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// A Grid measures a child in a Star track against that track's share of the extent it is offered, as WinUI does, so
/// what fits itself to a width (wrapped text) fits the grid's; beside an Auto track, a Star track's share is what the
/// Auto tracks leave, measured once they are sized, as WinUI measures star cells after auto ones. What the grid desires
/// is its content, not that share, so a grid that doesn't stretch (one centred in its slot) is as large as what it holds.
/// </summary>
public sealed class GridStarMeasureTests
{
	private const float FontSize = 19f;
	private const string Long = "Copy a link to join the event in a browser";

	private static TextBlock Wrapped() => new() { Text = Long, FontSize = FontSize, TextWrapping = TextWrapping.Wrap };

	private static void Lay(UIElement content, float width)
	{
		var root = new UIRoot(new DrawListId(0)) { Content = content };
		root.LayoutPass(new Size(width, 600));
	}

	[Test]
	public void Text_in_a_plain_grid_wraps_at_the_grids_width()
	{
		var text = Wrapped();
		var grid = new Grid { Width = 200 };
		grid.Children.Add(text);
		// A horizontal stack offers its children unlimited width; the grid's own Width bounds its star column
		var frame = new StackPanel { Orientation = Orientation.Horizontal };
		frame.Children.Add(grid);
		Lay(frame, 1280);
		text.DesiredSize.Width.ShouldBeLessThanOrEqualTo(200f);
		text.DesiredSize.Height.ShouldBeGreaterThan(FontAtlas.Default.LineHeight * FontSize * 1.5f);
	}

	[Test]
	public void Star_columns_measure_at_their_share_after_pixel_columns()
	{
		var left = Wrapped();
		var right = Wrapped();
		var grid = new Grid { Width = 500 };
		grid.ColumnDefinitions.Add(new GridLength(100, GridUnitType.Pixel));
		grid.ColumnDefinitions.Add(new GridLength(1, GridUnitType.Star));
		grid.ColumnDefinitions.Add(new GridLength(3, GridUnitType.Star));
		Grid.SetColumn(left, 1);
		Grid.SetColumn(right, 2);
		grid.Children.Add(left);
		grid.Children.Add(right);
		Lay(grid, 1280);
		left.DesiredSize.Width.ShouldBeLessThanOrEqualTo(100f + 0.01f);    // a quarter of the 400 left
		right.DesiredSize.Width.ShouldBeLessThanOrEqualTo(300f + 0.01f);   // three quarters
	}

	[Test]
	public void A_star_column_beside_an_auto_column_measures_at_what_the_auto_column_leaves()
	{
		var text = Wrapped();
		var label = new Border { Width = 50, Height = 10 };
		var grid = new Grid { Width = 200 };
		grid.ColumnDefinitions.Add(GridLength.Auto);
		grid.ColumnDefinitions.Add(new GridLength(1, GridUnitType.Star));
		Grid.SetColumn(text, 1);
		grid.Children.Add(label);
		grid.Children.Add(text);
		Lay(grid, 1280);
		text.DesiredSize.Width.ShouldBeLessThanOrEqualTo(150f + 0.01f); // the 200 less the Auto column's 50
		text.DesiredSize.Height.ShouldBeGreaterThan(FontAtlas.Default.LineHeight * FontSize * 1.5f);
	}

	// A grid centred in its slot, holding a 200×100 panel: what a shell puts its page in.
	private static Grid Centred()
	{
		var slot = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
		slot.Children.Add(new Border { Width = 200, Height = 100 });
		return slot;
	}

	[Test]
	public void A_centred_grid_in_a_star_cell_is_as_large_as_its_content()
	{
		// The cell offers the slot its whole share, 1280×600; the slot desires its content, and so is centred in the cell
		var slot = Centred();
		var cell = new Grid();
		cell.Children.Add(slot);
		Lay(cell, 1280);
		slot.DesiredSize.Width.ShouldBe(200f);
		slot.DesiredSize.Height.ShouldBe(100f);
		slot.LayoutRect.ShouldBe(new Rect(540f, 250f, 200f, 100f));
	}

	[Test]
	public void A_centred_grid_in_a_star_row_beside_auto_rows_is_as_large_as_its_content()
	{
		// The Star row is measured again for its share once the Auto rows are sized, 600 less the bar's 40; the slot
		// still desires its content, and is centred in the 1280×560 row
		var slot = Centred();
		var middle = new Grid();
		middle.Children.Add(slot);
		var page = new Grid();
		page.RowDefinitions.Add(GridLength.Auto);
		page.RowDefinitions.Add(GridLength.Star);
		page.RowDefinitions.Add(GridLength.Auto);
		page.Children.Add(new Border { Height = 40 });
		Grid.SetRow(middle, 1);
		page.Children.Add(middle);
		Lay(page, 1280);
		slot.LayoutRect.ShouldBe(new Rect(540f, 230f, 200f, 100f));
	}

	[Test]
	public void A_stretched_grid_in_a_star_cell_still_fills_it()
	{
		var panel = new Border { Width = 200, Height = 100 };
		var slot = new Grid();
		slot.Children.Add(panel);
		var cell = new Grid();
		cell.Children.Add(slot);
		Lay(cell, 1280);
		slot.LayoutRect.ShouldBe(new Rect(0f, 0f, 1280f, 600f));
		panel.LayoutRect.ShouldBe(new Rect(540f, 250f, 200f, 100f));
	}

	[Test]
	public void Text_in_a_centred_grid_wraps_at_the_share_offered_and_the_grid_is_as_wide_as_the_text()
	{
		var text = Wrapped();
		var slot = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
		slot.Children.Add(text);
		var cell = new Grid { Width = 200 };
		cell.Children.Add(slot);
		Lay(cell, 1280);
		text.DesiredSize.Width.ShouldBeLessThanOrEqualTo(200f);
		text.DesiredSize.Height.ShouldBeGreaterThan(FontAtlas.Default.LineHeight * FontSize * 1.5f);
		slot.LayoutRect.Width.ShouldBe(text.DesiredSize.Width, 1f);
	}

	// A centred grid of two Star columns, 1* and 2*: a 50-wide child in the first, and a 300-wide one spanning both.
	private static (Grid Grid, Border Header) Spanned()
	{
		var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
		grid.ColumnDefinitions.Add(new GridLength(1, GridUnitType.Star));
		grid.ColumnDefinitions.Add(new GridLength(2, GridUnitType.Star));
		grid.Children.Add(new Border { Width = 50, Height = 20 });
		var header = new Border { Width = 300, Height = 20 };
		Grid.SetColumnSpan(header, 2);
		grid.Children.Add(header);
		return (grid, header);
	}

	[Test]
	public void A_child_spanning_star_columns_is_counted_in_what_the_grid_desires()
	{
		// Offered the cell's whole share: the grid desires the header's width, not the single-cell child's alone
		var (grid, header) = Spanned();
		var cell = new Grid();
		cell.Children.Add(grid);
		Lay(cell, 1280);
		grid.DesiredSize.Width.ShouldBe(300f, 0.01f);
		header.LayoutRect.Width.ShouldBe(300f, 0.01f);
	}

	[Test]
	public void A_child_spanning_star_columns_is_counted_when_the_grid_is_offered_unlimited_width()
	{
		// A horizontal stack offers unlimited width, where a Star track sizes to its content as an Auto one does
		var (grid, header) = Spanned();
		var stack = new StackPanel { Orientation = Orientation.Horizontal };
		stack.Children.Add(grid);
		Lay(stack, 1280);
		grid.DesiredSize.Width.ShouldBe(300f, 0.01f);
		header.LayoutRect.Width.ShouldBe(300f, 0.01f);
	}
}
