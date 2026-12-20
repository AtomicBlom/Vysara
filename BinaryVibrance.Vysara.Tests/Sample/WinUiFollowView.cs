namespace BinaryVibrance.Vysara.Tests.Sample;

/// <summary>Code-behind for <c>WinUiFollowView.xaml</c>: a view model with a member named as one of the view's elements'
/// dependency properties is.</summary>
internal sealed partial class WinUiFollowView
{
	public WinUiFollowViewModel ViewModel { get; } = new();

	public WinUiFollowView() => InitializeComponent();
}

/// <summary>The view model of <c>WinUiFollowView.xaml</c>, whose <c>Height</c> a path reads through.</summary>
internal sealed class WinUiFollowViewModel
{
	public FollowedName Height { get; } = new();
}

/// <summary>What <c>WinUiFollowViewModel.Height</c> holds: a name.</summary>
internal sealed class FollowedName
{
	public string Name { get; } = "tall";
}
