using System.ComponentModel;

namespace BinaryVibrance.Vysara.Generated;

/// <summary>
/// What a generated <c>InitializeComponent</c> asks the view itself, and an application's own control, for the resource a
/// <c>{StaticResource}</c> names. It looks in their own dictionary alone, where
/// <see cref="FrameworkElement.FindResource"/> would go on up the tree: a view that hot reload builds again is in one
/// already, and what is above it there is not above it when the application starts. In a namespace markup doesn't map, since
/// it is for generated code only.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class OwnResources
{
	/// <summary>The resource with <paramref name="key"/> in <paramref name="resources"/> or the dictionaries merged into it;
	/// null where there is none, or no dictionary.</summary>
	public static object? Find(ResourceDictionary? resources, string key) =>
		resources is not null && resources.TryFind(key, out var value) ? value : null;
}
