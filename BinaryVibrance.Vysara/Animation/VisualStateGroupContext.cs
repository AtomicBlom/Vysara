namespace BinaryVibrance.Vysara.Animation;

/// <summary>What a visual state entered keeps of the properties a state left set, so leaving the old state releases none
/// of them: those the new state sets too, by setter or animation.</summary>
internal interface IKeepsProperties
{
	/// <summary>Whether <paramref name="property"/> of <paramref name="owner"/> is kept; false for an animation whose
	/// delegates were set in code, which names neither.</summary>
	bool Keeps(DependencyObject? owner, IAnimationTarget? property);
}

/// <summary>A visual state's setter bound to the property its path reaches, with the value it writes there.</summary>
internal readonly record struct SetterValue(ObjectBinding Binding, object? Value);

/// <summary>A property an animation of a storyboard not yet begun will drive, found by walking its path, and whether the
/// storyboard is a transition's own rather than the state entered's.</summary>
internal readonly record struct Driven(DependencyObject Owner, IAnimationTarget Property, AnimationTimeline Animation, bool OfTransition)
{
	public bool Is(DependencyObject? owner, IAnimationTarget? property) => ReferenceEquals(Owner, owner) && ReferenceEquals(Property, property);
}

/// <summary>
/// What a <see cref="VisualStateGroup"/> runs and has applied, as WinUI's <c>VisualStateGroupContext</c>: the storyboards
/// it runs or holds, the setters it has applied, and a timed transition under way. The lists are kept and reused, so a
/// state change allocates nothing once warm.
/// </summary>
internal sealed class VisualStateGroupContext : IKeepsProperties
{
	/// <summary>The storyboards the group runs or holds, on its clock: the current state's, beside a transition's that took
	/// no time, or while a timed transition runs, the transition's own and the one generated for it.</summary>
	public List<Storyboard> Active = [];

	/// <summary>The storyboards a change is beginning, which become <see cref="Active"/>.</summary>
	public List<Storyboard> Beginning = [];

	/// <summary>The setters applied, WinUI's active property setters: the current state's, or while a timed transition runs,
	/// those of the state before whose properties the transition, or the state it enters, still sets.</summary>
	public List<SetterValue> Applied = [];

	/// <summary>The setters of the state a change enters, bound and checked, applied at once or once a timed transition has
	/// run.</summary>
	public List<SetterValue> Entering = [];

	/// <summary>While a timed transition runs, the setters it holds back until it has.</summary>
	public List<SetterValue> Pending = [];

	/// <summary>During a timed change, the properties the animations of storyboards not yet begun will drive.</summary>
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

	/// <summary>Whether <paramref name="storyboard"/> is among those <see cref="Beginning"/>.</summary>
	public bool IsBeginning(Storyboard storyboard)
	{
		for (var i = 0; i < Beginning.Count; i++)
		{
			if (ReferenceEquals(Beginning[i], storyboard))
				return true;
		}
		return false;
	}
}

/// <summary>
/// A timed <see cref="VisualTransition"/> under way on <see cref="Clock"/>, listed there until it has run: then
/// <see cref="VisualStateManager"/> enters <see cref="State"/>, as WinUI's <c>FinishVisualTransition</c> does.
/// </summary>
internal sealed class VisualTransitionRun(VisualStateGroup group, VisualState state, Storyboard? storyboard, Storyboard generated, double seconds, AnimationClock clock)
{
	/// <summary>Seconds since the transition began.</summary>
	public double Elapsed;

	public VisualStateGroup Group => group;

	public VisualState State => state;

	public AnimationClock Clock => clock;

	/// <summary>Whether the transition has run: its generated duration has passed, and neither its storyboard nor the one
	/// generated for it is still running.</summary>
	public bool HasRun(AnimationClock on) =>
		Elapsed >= seconds && (storyboard is null || !on.IsRunning(storyboard)) && !on.IsRunning(generated);

	/// <summary>Enter the state now; with <paramref name="skipToFill"/> its storyboard begins at its end, as a change without
	/// transitions shows it.</summary>
	public void Finish(bool skipToFill) => VisualStateManager.FinishTransition(this, skipToFill);
}
