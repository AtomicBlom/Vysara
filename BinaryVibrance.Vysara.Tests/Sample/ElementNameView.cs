using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace BinaryVibrance.Vysara.Tests.Sample;

/// <summary>Code-behind for <c>ElementNameView.xaml</c>: a page whose rows reach its view model.</summary>
internal sealed partial class ElementNameView
{
	public LedgerViewModel ViewModel { get; } = new();

	public ElementNameView() => InitializeComponent();
}

/// <summary>What <c>ElementNameView.xaml</c> shows: lines to decide, one command that decides any of them, and a currency
/// every row shows.</summary>
internal sealed class LedgerViewModel : INotifyPropertyChanged
{
	public LedgerViewModel()
	{
		foreach (var title in new[] { "rent", "fuel", "food" })
			Lines.Add(new LedgerLine(title));
		DecideCommand = new LedgerCommand(line => Decided.Add((LedgerLine)line!), line => line is LedgerLine { IsOpen: true });
	}

	public string Currency { get; set => Set(ref field, value); } = "EUR";

	public bool ShowNotes { get; set => Set(ref field, value); }

	public ObservableCollection<LedgerLine> Lines { get; } = [];

	public LedgerCommand DecideCommand { get; }

	public List<LedgerLine> Decided { get; } = [];

	/// <summary>How many handlers listen for its changes, which is how a test sees what still holds on to it.</summary>
	public int Listeners => PropertyChanged?.GetInvocationList().Length ?? 0;

	public event PropertyChangedEventHandler? PropertyChanged;

	private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
	{
		if (EqualityComparer<T>.Default.Equals(field, value))
			return;
		field = value;
		PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
	}
}

/// <summary>One line of the ledger: it can be decided while it is open.</summary>
internal sealed class LedgerLine(string title)
{
	public string Title { get; } = title;

	public bool IsOpen { get; set; } = true;

	public string[] Notes { get; } = [title + " note"];
}

/// <summary>A command as a view model's toolkit makes one, which counts who listens to it.</summary>
internal sealed class LedgerCommand(Action<object?> execute, Func<object?, bool> canExecute) : ICommand
{
	public event EventHandler? CanExecuteChanged;

	public int Listeners => CanExecuteChanged?.GetInvocationList().Length ?? 0;

	public bool CanExecute(object? parameter) => canExecute(parameter);

	public void Execute(object? parameter) => execute(parameter);

	public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
