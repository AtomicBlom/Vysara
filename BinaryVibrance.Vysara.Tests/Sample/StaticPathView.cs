using System.ComponentModel;

namespace BinaryVibrance.Vysara.Tests.Sample;

/// <summary>Code-behind for <c>StaticPathView.xaml</c>, whose bindings start at static members of
/// <see cref="StaticSettings"/>; its own items feed the template.</summary>
internal sealed partial class StaticPathView
{
	public List<string> Items { get; } = ["one"];

	public StaticPathView() => InitializeComponent();
}

/// <summary>What <c>StaticPathView.xaml</c> binds to with no page in the way, as an app's settings are: a constant, a range
/// in a static field, and a static property holding a profile whose name changes.</summary>
internal static class StaticSettings
{
	public const string Title = "Settings";

	public static readonly (double Least, double Most) GainRange = (0.25d, 4d);

	public static StaticProfile Current { get; } = new();

	public static string Shout(string name) => name.ToUpperInvariant();
}

/// <summary>The profile <see cref="StaticSettings.Current"/> holds.</summary>
internal sealed class StaticProfile : INotifyPropertyChanged
{
	public string Name
	{
		get;
		set
		{
			if (field == value)
				return;
			field = value;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
		}
	} = "Ada";

	public event PropertyChangedEventHandler? PropertyChanged;
}
