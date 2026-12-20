namespace BinaryVibrance.Vysara.Animation;

/// <summary>What a visual state entered keeps of the properties a state left set, so leaving the old state releases none
/// of them: those the new state sets too, by setter or animation.</summary>
internal interface IKeepsProperties
{
	/// <summary>Whether <paramref name="property"/> of <paramref name="owner"/> is kept; false for an animation whose
	/// delegates were set in code, which names neither.</summary>
	bool Keeps(DependencyObject? owner, IAnimationTarget? property);
}

/// <summary>What sets properties before a storyboard checked now begins (<see cref="AnimationClock.Check"/>), so an
/// animation of one with no <c>From</c> starts from that rather than from what the property shows now.</summary>
internal interface IGivesStarts
{
	/// <summary>Whether something sets <paramref name="property"/> of <paramref name="owner"/> before the storyboard begins:
	/// <paramref name="value"/> is the value it sets, or null where that isn't known until then.</summary>
	bool Gives(DependencyObject? owner, IAnimationTarget? property, out object? value);
}

/// <summary>A visual state's setter bound to the property its path reaches, with the value it writes there.</summary>
internal readonly record struct SetterValue(ObjectBinding Binding, object? Value);

/// <summary>A property an animation of a storyboard not yet begun will drive, found by walking its path, and whether the
/// storyboard is a transition's, its own or the one generated for it, rather than the state entered's.</summary>
internal readonly record struct Driven(DependencyObject Owner, IAnimationTarget Property, AnimationTimeline Animation, bool OfTransition)
{
	public bool Is(DependencyObject? owner, IAnimationTarget? property) => ReferenceEquals(Owner, owner) && ReferenceEquals(Property, property);
}

/// <summary>
/// What a <see cref="VisualStateGroup"/> runs and has applied, as WinUI's <c>VisualStateGroupContext</c>: the storyboards
/// it runs or holds, the setters it has applied, and a timed transition under way. The lists, the storyboards generated for
/// timed transitions and their animations, and the record of a transition under way are kept and reused, so a state change
/// allocates nothing once warm, through a timed transition too.
/// </summary>
internal sealed class VisualStateGroupContext : IKeepsProperties, IGivesStarts
{
	/// <summary>The storyboards built for the group's timed transitions, and their animations.</summary>
	public readonly GeneratedTransition Generated = new();

	/// <summary>The record of the group's timed transition, reused by each.</summary>
	public VisualTransitionRun? Run;

	/// <summary>The storyboards the group runs or holds, on its clock: the current state's, beside a transition's that took
	/// no time, or while a timed transition runs, the transition's own and the one generated for it.</summary>
	public List<Storyboard> Active = [];

	/// <summary>The storyboards a change is beginning, which become <see cref="Active"/>.</summary>
	public List<Storyboard> Beginning = [];

	/// <summary>The setters applied, WinUI's active property setters: the current state's, or while a timed transition runs,
	/// those of the state before whose properties the transition, or the state it enters, still sets.</summary>
	public List<SetterValue> Applied = [];

	/// <summary>The clock <see cref="Applied"/> were applied on, which says whether each still holds its property; null for
	/// setters applied with no clock, which are released when left whatever has set their properties since.</summary>
	public AnimationClock? AppliedOn;

	/// <summary>The setters of the state a change enters, bound and checked, applied at once or once a timed transition has
	/// run.</summary>
	public List<SetterValue> Entering = [];

	/// <summary>While a timed transition runs, the setters it holds back until it has.</summary>
	public List<SetterValue> Pending = [];

	/// <summary>During a change, the properties the animations of storyboards not yet begun will drive.</summary>
	public List<Driven> Targets = [];

	/// <summary>The timed transition under way, if any.</summary>
	public VisualTransitionRun? Transition;

	/// <summary>Whether the state being entered sets the property: by one of <see cref="Entering"/>, an animation of a
	/// storyboard <see cref="Beginning"/>, or one of <see cref="Targets"/>.</summary>
	public bool Keeps(DependencyObject? owner, IAnimationTarget? property)
	{
		if (owner is null || property is null)
			return false;
		for (var i = 0; i < Entering.Count; i++)
		{
			if (Entering[i].Binding.Drives(owner, property))
				return true;
		}
		for (var i = 0; i < Beginning.Count; i++)
		{
			var children = Beginning[i].Children;
			for (var c = 0; c < children.Count; c++)
			{
				if (children[c] is AnimationTimeline anim && ReferenceEquals(anim.BoundProperty, property) && ReferenceEquals(anim.BoundOwner, owner))
					return true;
			}
		}
		for (var i = 0; i < Targets.Count; i++)
		{
			if (Targets[i].Is(owner, property))
				return true;
		}
		return false;
	}

	/// <summary>Whether the change sets the property before the state entered's storyboard begins: by one of
	/// <see cref="Entering"/>, whose value is known, or an animation of the transition among <see cref="Targets"/>, whose
	/// value isn't. A setter is applied after the transition's storyboard begins, so its value is the one given.</summary>
	public bool Gives(DependencyObject? owner, IAnimationTarget? property, out object? value)
	{
		value = null;
		if (owner is null || property is null)
			return false;
		for (var i = Entering.Count - 1; i >= 0; i--)
		{
			if (Entering[i].Binding.Drives(owner, property))
			{
				value = Entering[i].Value;
				return true;
			}
		}
		for (var i = 0; i < Targets.Count; i++)
		{
			if (Targets[i].OfTransition && Targets[i].Is(owner, property))
				return true;
		}
		return false;
	}

	/// <summary>Whether <paramref name="storyboard"/> is among those <see cref="Beginning"/>.</summary>
	public bool IsBeginning(Storyboard storyboard) => Contains(Beginning, storyboard);

	/// <summary>Whether <paramref name="storyboard"/> is among those <see cref="Active"/>.</summary>
	public bool IsActive(Storyboard storyboard) => Contains(Active, storyboard);

	private static bool Contains(List<Storyboard> storyboards, Storyboard storyboard)
	{
		for (var i = 0; i < storyboards.Count; i++)
		{
			if (ReferenceEquals(storyboards[i], storyboard))
				return true;
		}
		return false;
	}
}

/// <summary>
/// A timed <see cref="VisualTransition"/> under way on <see cref="Clock"/>, listed there until it has run: then
/// <see cref="VisualStateManager"/> enters <see cref="State"/>, as WinUI's <c>FinishVisualTransition</c> does. A group keeps
/// one and starts it again for each of its timed transitions.
/// </summary>
internal sealed class VisualTransitionRun(VisualStateGroup group)
{
	private Storyboard? _storyboard;
	private Storyboard _generated = null!;
	private double _seconds;

	/// <summary>Seconds since the transition began.</summary>
	public double Elapsed;

	public VisualStateGroup Group => group;

	public VisualState State { get; private set; } = null!;

	public AnimationClock Clock { get; private set; } = null!;

	/// <summary>Start a transition to <paramref name="state"/> on <paramref name="clock"/>, running its own
	/// <paramref name="storyboard"/> and the one <paramref name="generated"/> for it, for at least
	/// <paramref name="seconds"/>.</summary>
	public void Start(VisualState state, Storyboard? storyboard, Storyboard generated, double seconds, AnimationClock clock)
	{
		(State, _storyboard, _generated, _seconds, Clock) = (state, storyboard, generated, seconds, clock);
		Elapsed = 0;
	}

	/// <summary>Whether the transition has run: its generated duration has passed, and neither its storyboard nor the one
	/// generated for it is still running.</summary>
	public bool HasRun(AnimationClock on) =>
		Elapsed >= _seconds && (_storyboard is null || !on.IsRunning(_storyboard)) && !on.IsRunning(_generated);

	/// <summary>Enter the state now; with <paramref name="skipToFill"/> its storyboard begins at its end, as a change without
	/// transitions shows it.</summary>
	public void Finish(bool skipToFill) => VisualStateManager.FinishTransition(this, skipToFill);
}
