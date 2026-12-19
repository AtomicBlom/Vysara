using System.Windows.Input;

using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Drawing;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// <see cref="ButtonBase.Command"/> / <see cref="ButtonBase.CommandParameter"/>: a click
/// executes the command with the parameter, and while a command is set the button's <c>IsEnabled</c> tracks
/// <see cref="ICommand.CanExecute"/>, following <c>CanExecuteChanged</c> while the button is in a live tree.
/// </summary>
public sealed class CommandTests
{
	private sealed class RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null) : ICommand
	{
		public event EventHandler? CanExecuteChanged;

		public int Listeners => CanExecuteChanged?.GetInvocationList().Length ?? 0;

		public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter) ?? true;

		public void Execute(object? parameter) => execute(parameter);

		public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
	}

	// A button in a live tree, which is when it follows its command.
	private static (Button Button, UIRoot Root) Live(Button button) => (button, new UIRoot(new DrawListId(0)) { Content = button });

	[Test]
	public void Click_executes_the_command_with_the_parameter()
	{
		object? received = null;
		var count = 0;
		var button = new Button { CommandParameter = "p" };
		button.Command = new RelayCommand(p => { received = p; count++; });

		button.PerformClick();

		count.ShouldBe(1);
		received.ShouldBe("p");
	}

	[Test]
	public void CanExecute_drives_IsEnabled()
	{
		var can = false;
		var command = new RelayCommand(_ => { }, _ => can);
		var (button, _) = Live(new Button { Command = command });

		button.IsEnabled.ShouldBeFalse();   // CanExecute was false when the command was assigned

		can = true;
		command.RaiseCanExecuteChanged();

		button.IsEnabled.ShouldBeTrue();
	}

	/// <summary>A command's CanExecute is folded into the effective IsEnabled, as WinUI folds it, rather than written over the
	/// author's value: a button its author disabled stays disabled however the command changes, and keeps its own value.</summary>
	[Test]
	public void CanExecute_never_overrides_the_authors_IsEnabled()
	{
		var can = true;
		var command = new RelayCommand(_ => { }, _ => can);
		var (button, _) = Live(new Button { IsEnabled = false, Command = command });

		button.IsEnabled.ShouldBeFalse(); // the author's false, though the command can execute
		can = false;
		command.RaiseCanExecuteChanged();
		can = true;
		command.RaiseCanExecuteChanged();
		button.IsEnabled.ShouldBeFalse();

		button.ClearValue(Control.IsEnabledProperty);
		button.IsEnabled.ShouldBeTrue(); // the command can, and the author no longer says otherwise
		can = false;
		command.RaiseCanExecuteChanged();
		button.IsEnabled.ShouldBeFalse();
		button.HasLocalValue(Control.IsEnabledProperty).ShouldBeFalse(); // the command never wrote one
	}

	[Test]
	public void Execute_is_gated_by_CanExecute()
	{
		var count = 0;
		var button = new Button { Command = new RelayCommand(_ => count++, _ => false) };

		button.PerformClick();

		count.ShouldBe(0);
	}

	/// <summary>A button listens to its command only while it is in a live tree, so a command that outlives it, as a page's
	/// view model's does the rows of a list, holds no button that has left; one joining a tree reads CanExecute again.</summary>
	[Test]
	public void A_button_follows_its_command_only_while_in_a_live_tree()
	{
		var can = true;
		var command = new RelayCommand(_ => { }, _ => can);
		var button = new Button { Command = command };
		command.Listeners.ShouldBe(0);

		can = false;
		command.RaiseCanExecuteChanged();
		button.IsEnabled.ShouldBeTrue(); // not live: not listening

		var root = new UIRoot(new DrawListId(0)) { Content = button };
		command.Listeners.ShouldBe(1);
		button.IsEnabled.ShouldBeFalse(); // joining read CanExecute again

		var other = new RelayCommand(_ => { });
		button.Command = other;
		command.Listeners.ShouldBe(0);
		other.Listeners.ShouldBe(1);
		button.IsEnabled.ShouldBeTrue();

		root.Content = null;
		other.Listeners.ShouldBe(0);
	}

	// A template's bindings that set the command the page holds when the row joins a tree, as a generated helper for
	// {Binding ElementName=Root, Path=ViewModel.Command} does.
	private sealed class CommandFromPage(Button button, Func<ICommand> held) : IDataTemplateBindings
	{
		public void Attach() => button.Command = held();

		public void Detach() { }
	}

	/// <summary>When the button is a template's root, its bindings attach as it joins a tree, and may set a command the page
	/// took up while the row was away: the button listens to that one, once, and lets it go when it leaves.</summary>
	[Test]
	public void A_command_set_as_its_template_root_joins_is_listened_to_once()
	{
		var first = new RelayCommand(_ => { });
		var later = new RelayCommand(_ => { });
		ICommand held = first;
		var button = new Button { Command = first };
		DataTemplate.SetBindings(button, new CommandFromPage(button, () => held));

		var root = new UIRoot(new DrawListId(0)) { Content = button };
		first.Listeners.ShouldBe(1);
		root.Content = null;
		first.Listeners.ShouldBe(0);

		held = later;
		root.Content = button;
		first.Listeners.ShouldBe(0);
		later.Listeners.ShouldBe(1);

		root.Content = null;
		later.Listeners.ShouldBe(0);
	}
}
