using System.ComponentModel;

namespace BinaryVibrance.Vysara.Tests.Sample;

/// <summary>Code-behind for <c>RootBindChoiceView.xaml</c>: a view whose rows pick among choices its constructor sets after
/// <c>InitializeComponent</c>.</summary>
internal sealed partial class RootBindChoiceView
{
	public List<string>? Choices { get; private set; }

	public List<ChoiceRow> Rows { get; } = [new() { Choice = 2 }];

	public RootBindChoiceView()
	{
		InitializeComponent();
		Choices = ["low", "mid", "high"];
	}
}

/// <summary>The rows the early list of <c>RootBindChoiceView.xaml</c> shows, built as it gets its template.</summary>
internal sealed class ChoiceRows : List<ChoiceRow>
{
	public ChoiceRows() => Add(new ChoiceRow { Choice = 1 });
}

/// <summary>A row of <c>RootBindChoiceView.xaml</c>: the index of its choice.</summary>
internal sealed class ChoiceRow : INotifyPropertyChanged
{
	public int Choice
	{
		get;
		set
		{
			field = value;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Choice)));
		}
	}

	public event PropertyChangedEventHandler? PropertyChanged;
}
