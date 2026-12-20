using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Drawing;
using BinaryVibrance.Vysara.Media;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// The tree walked and changed from outside it: <see cref="VisualTreeHelper"/>'s parent and children, and a panel's
/// <see cref="UIElementCollection"/> finding and removing a child as WinUI's does.
/// </summary>
public sealed class VisualTreeTests
{
	[Test]
	public void The_helper_walks_up_and_down_a_tree()
	{
		var leaf = new Border();
		var inner = new StackPanel();
		inner.Children.Add(leaf);
		var outer = new Grid();
		outer.Children.Add(new TextBlock());
		outer.Children.Add(inner);

		VisualTreeHelper.GetParent(leaf).ShouldBe(inner);
		VisualTreeHelper.GetParent(inner).ShouldBe(outer);
		VisualTreeHelper.GetParent(outer).ShouldBeNull();
		VisualTreeHelper.GetChildrenCount(outer).ShouldBe(2);
		VisualTreeHelper.GetChild(outer, 1).ShouldBe(inner);
		Should.Throw<ArgumentOutOfRangeException>(() => VisualTreeHelper.GetChild(outer, 2));
	}

	[Test]
	public void A_child_is_found_and_removed_by_itself()
	{
		var panel = new StackPanel();
		var first = new Border();
		var second = new Border();
		panel.Children.Add(first);
		panel.Children.Add(second);

		panel.Children.IndexOf(second).ShouldBe(1);
		panel.Children.Contains(first).ShouldBeTrue();
		panel.Children.Remove(first).ShouldBeTrue();
		VisualTreeHelper.GetParent(first).ShouldBeNull();
		panel.Children.Count.ShouldBe(1);
		panel.Children.IndexOf(second).ShouldBe(0);
		panel.Children.Remove(first).ShouldBeFalse();
	}

	[Test]
	public void Loading_is_raised_each_time_an_element_joins_a_live_tree_before_its_children_join()
	{
		var child = new Border();
		var parent = new Border { Child = child };
		var heard = new List<string>();
		parent.Loading += (sender, _) =>
		{
			sender.ShouldBeSameAs(parent);
			heard.Add(child.AttachedRoot is null ? "parent" : "parent, child live");
		};
		child.Loading += (_, _) => heard.Add("child");

		heard.ShouldBeEmpty(); // not in a live tree yet
		var root = new UIRoot(new DrawListId(0)) { Content = parent };
		heard.ShouldBe(["parent", "child"]);

		root.Content = null;
		heard.Count.ShouldBe(2);
		root.Content = parent;
		heard.ShouldBe(["parent", "child", "parent", "child"]);
	}
}
