using System.ComponentModel;

namespace BinaryVibrance.Vysara.Tests.Sample;

/// <summary>Code-behind for <c>RootBindOrderView.xaml</c>: a view whose rows can be built before it is, and whose
/// caption its constructor sets after <c>InitializeComponent</c>.</summary>
internal sealed partial class RootBindOrderView : INotifyPropertyChanged
{
	public OrderRows Rows { get; } = new();

	public string Caption
	{
		get;
		set
		{
			field = value;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Caption)));
		}
	} = "unset";

	public event PropertyChangedEventHandler? PropertyChanged;

	public RootBindOrderView()
	{
		InitializeComponent();
		Caption = "set after";
	}
}

/// <summary>The one row each list of <c>RootBindOrderView.xaml</c> shows.</summary>
internal sealed class OrderRows : List<string>
{
	public OrderRows() => Add("a");
}
