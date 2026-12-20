using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace BinaryVibrance.Vysara.Tests.DiagnosticsOff;

/// <summary>The hand-authored half of <c>BindOffView.xaml</c>.</summary>
internal sealed partial class BindOffView
{
	public BindOffViewModel ViewModel { get; } = new();

	public BindOffView() => InitializeComponent();

	private static string Shout(string text) => text.ToUpperInvariant();
}

/// <summary>The view model of <c>BindOffView.xaml</c>.</summary>
internal sealed class BindOffViewModel : INotifyPropertyChanged
{
	public string Caption
	{
		get;
		set { field = value; Changed(); }
	} = "first";

	public double Volume
	{
		get;
		set { field = value; Changed(); }
	} = 30;

	public List<BindOffRow> Rows { get; } = [new() { Name = "a" }, new() { Name = "b" }];

	public event PropertyChangedEventHandler? PropertyChanged;

	private void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>A row of <c>BindOffView.xaml</c>'s list.</summary>
internal sealed class BindOffRow : INotifyPropertyChanged
{
	public string Name
	{
		get;
		set { field = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name))); }
	} = "";

	public event PropertyChangedEventHandler? PropertyChanged;
}
