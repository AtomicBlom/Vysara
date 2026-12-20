namespace BinaryVibrance.Vysara.Animation;

/// <summary>
/// A set of mutually exclusive <see cref="VisualState"/>s — e.g. the <c>CommonStates</c> group
/// (<c>Normal</c>/<c>PointerOver</c>/<c>Pressed</c>). Exactly one state in a group is current at a time; entering a
/// new one stops the previous state's storyboard and releases its setters. Groups are independent of one another.
/// </summary>
public sealed class VisualStateGroup
{
	private VisualStateGroupContext? _context;

	/// <summary>The group name (groups are addressed only indirectly, by the state name they contain).</summary>
	public required string Name { get; init; }

	/// <summary>The states in this group.</summary>
	public IList<VisualState> States { get; } = [];

	/// <summary>How the group goes from one of its states to another, as WinUI's <c>VisualStateGroup.Transitions</c>: see
	/// <see cref="VisualTransition"/>.</summary>
	public IList<VisualTransition> Transitions { get; } = [];

	/// <summary>The state currently active in this group, if any: the state entered, even while a timed transition to it
	/// runs, as WinUI's is.</summary>
	public VisualState? CurrentState { get; internal set; }

	/// <summary>The clock the group's storyboards run or hold their values on, which releases them when the state is left;
	/// null when the state was shown with no clock, its values written directly.</summary>
	internal AnimationClock? CurrentClock { get; set; }

	/// <summary>What the group runs and has applied, made on its first state change.</summary>
	internal VisualStateGroupContext Context => _context ??= new VisualStateGroupContext();

	/// <summary>The context, when the group has changed state at all.</summary>
	internal VisualStateGroupContext? ContextIfAny => _context;
}
