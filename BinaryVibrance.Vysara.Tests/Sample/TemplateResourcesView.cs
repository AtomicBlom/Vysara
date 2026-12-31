namespace BinaryVibrance.Vysara.Tests.Sample;

/// <summary>Code-behind for <c>TemplateResourcesView.xaml</c>: a view whose templates name resources declared above
/// them.</summary>
internal sealed partial class TemplateResourcesView
{
	public OrderRows Rows { get; } = new();

	public TemplateResourcesView() => InitializeComponent();
}
