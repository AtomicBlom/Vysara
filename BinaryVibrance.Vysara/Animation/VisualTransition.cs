namespace BinaryVibrance.Vysara.Animation;

/// <summary>
/// How a <see cref="VisualStateGroup"/> goes from one of its states to another, as WinUI's <c>VisualTransition</c> in
/// <c>&lt;VisualStateGroup.Transitions&gt;</c>. <see cref="VisualStateManager.GoToState"/> with <c>useTransitions</c> picks the
/// group's transition that best matches the change, by WinUI's rule: one naming both the state left (<see cref="From"/>) and the
/// state entered (<see cref="To"/>) first, then one naming only <see cref="To"/>, then one naming only <see cref="From"/>, the
/// first listed among equals; a name matching no state of the group is no constraint, and one naming neither is the default,
/// the last listed, taken when nothing else matches.
/// <para>
/// A transition that takes time (a <see cref="GeneratedDuration"/>, or a <see cref="Storyboard"/> that runs for some) runs
/// its storyboard and one generated for it, which animates each property the change moves from where it is to where the
/// state entered puts it, over <see cref="GeneratedDuration"/> with <see cref="GeneratedEasingFunction"/>: to the value a
/// setter of the state entered sets or an animation of it starts at, or, for one only the state left set, back to the
/// property's own value. Numbers, colours and points are animated; anything else changes when the transition has run. A
/// property the transition's own storyboard animates is left to it. The state entered applies its setters and begins its
/// storyboard once both have run; until then the state left's setters stay where the change moves their properties.
/// </para>
/// <para>
/// One that takes no time changes state at once, as with no transition, its storyboard begun first.
/// </para>
/// </summary>
public sealed class VisualTransition
{
	/// <summary>The state left that this transition is for, by name; null for any.</summary>
	public string? From { get; set; }

	/// <summary>The state entered that this transition is for, by name; null for any.</summary>
	public string? To { get; set; }

	/// <summary>How long the generated animations take. Zero, the default, moves each property at once.</summary>
	public TimeSpan GeneratedDuration { get; set; }

	/// <summary>The easing of the generated animations; null for none.</summary>
	public IEasingFunction? GeneratedEasingFunction { get; set; }

	/// <summary>Animations of the transition's own, run as it starts; a property one of them animates is not generated.</summary>
	public Storyboard? Storyboard { get; set; }

	/// <summary>Whether the transition takes no time, as WinUI's <c>IsZeroDuration</c>: no generated duration, and no storyboard
	/// or one whose animations all end at once.</summary>
	internal bool TakesNoTime => GeneratedDuration <= TimeSpan.Zero && (Storyboard is null || EndsAtOnce(Storyboard));

	// Whether every animation of the storyboard ends as it begins: none delayed, none with a duration.
	private static bool EndsAtOnce(Storyboard storyboard)
	{
		var children = storyboard.Children;
		for (var i = 0; i < children.Count; i++)
		{
			var child = children[i];
			if (child.BeginTime > TimeSpan.Zero || child.Duration > TimeSpan.Zero)
				return false;
		}
		return true;
	}
}
