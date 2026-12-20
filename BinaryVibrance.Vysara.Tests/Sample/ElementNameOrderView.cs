using System.ComponentModel;

namespace BinaryVibrance.Vysara.Tests.Sample;

/// <summary>Code-behind for <c>ElementNameOrderView.xaml</c>: a page whose rows can be built before it is, and whose
/// caption its constructor sets after <c>InitializeComponent</c>.</summary>
internal sealed partial class ElementNameOrderView : INotifyPropertyChanged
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

	public ElementNameOrderView()
	{
		InitializeComponent();
		Caption = "set after";
	}
}

/// <summary>The one row each list of <c>ElementNameOrderView.xaml</c> shows.</summary>
internal sealed class OrderRows : List<string>
{
	public OrderRows() => Add("a");
}
