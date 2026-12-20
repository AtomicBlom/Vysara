using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace BinaryVibrance.Vysara.Tests.Sample;

/// <summary>Code-behind for <c>WinUiBindView.xaml</c>: it sets its view model after <c>InitializeComponent</c>, as WinUI
/// code often does, has a private method a binding calls, and calls its <c>Bindings</c> as WinUI code-behind does.</summary>
internal sealed partial class WinUiBindView
{
	private readonly string _mark = "!";

	public WinUiBindViewModel ViewModel { get; set; }

	public WinUiBindView()
	{
		InitializeComponent();
		ViewModel = new WinUiBindViewModel { Caption = "set after" };
	}

	public void UpdateBindings() => Bindings.Update();

	public void StopTrackingBindings() => Bindings.StopTracking();

	// Called by {x:Bind Shout(ViewModel.Caption)}: a method of the view, private, as WinUI's x:Bind may call one.
	private string Shout(string caption) => caption.ToUpperInvariant() + _mark;
}

/// <summary>The view model of <c>WinUiBindView.xaml</c>.</summary>
internal sealed class WinUiBindViewModel : INotifyPropertyChanged
{
	public string Caption
	{
		get;
		set { field = value; Changed(); }
	} = "";

	public double Volume
	{
		get;
		set { field = value; Changed(); }
	} = 30;

	public WinUiBindFormatter Formatter
	{
		get;
		set { field = value; Changed(); }
	} = new("vm");

	public List<WinUiBindItem> Items { get; } = [new("a", 1), new("b", 2)];

	public event PropertyChangedEventHandler? PropertyChanged;

	private void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>What <c>{x:Bind ViewModel.Formatter.Describe(Search.Text)}</c> calls a method of.</summary>
internal sealed class WinUiBindFormatter(string prefix)
{
	public string Describe(string text) => $"{prefix}:{text}";
}

/// <summary>A row of <c>WinUiBindView.xaml</c>'s list, whose template calls its <c>Describe()</c>.</summary>
internal sealed class WinUiBindItem(string name, int count)
{
	public string Describe() => $"{name}x{count}";
}
