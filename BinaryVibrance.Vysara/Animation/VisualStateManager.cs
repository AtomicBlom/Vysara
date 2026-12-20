using BinaryVibrance.Vysara.Controls;

namespace BinaryVibrance.Vysara.Animation;

/// <summary>
/// Drives a control between named visual states, as WinUI's visual state manager does. The
/// <see cref="VisualStateGroupsProperty"/> attached property carries the groups on a control's template root;
/// <see cref="GoToState"/> enters the target state: it applies the state's setters, then begins its storyboard, then
/// leaves the state before, stopping what that ran and releasing what its setters set, except a property the state entered
/// sets too. A group's <see cref="VisualStateGroup.Transitions"/> may put a <see cref="VisualTransition"/> between two
/// states, which holds the state entered back while it runs. When the control is attached to a host its
/// <see cref="AnimationClock"/> runs the storyboards, from a first frame shown at once as in WinUI; when detached (or
/// <c>useTransitions</c> is false) the target state's end values are applied synchronously so headless tests still observe
/// the result.
/// </summary>
public static class VisualStateManager
{
	/// <summary>The visual-state groups attached to a control's template root.</summary>
	public static readonly DependencyProperty<FrameworkElement, List<VisualStateGroup>?> VisualStateGroupsProperty =
		DependencyProperty.RegisterAttached("VisualStateGroups",
			new PropertyMetadata<FrameworkElement, List<VisualStateGroup>?> { DefaultValue = null });

	/// <summary>Get (lazily creating) the visual-state group list attached to <paramref name="host"/>.</summary>
	public static List<VisualStateGroup> GetVisualStateGroups(FrameworkElement host)
	{
		var groups = host.GetValue(VisualStateGroupsProperty);
		if (groups is null)
		{
			groups = [];
			host.SetValue(VisualStateGroupsProperty, groups);
		}
		return groups;
	}

	/// <summary>Attach <paramref name="groups"/> to <paramref name="host"/> (called by a generated template factory).</summary>
	public static void SetVisualStateGroups(FrameworkElement host, List<VisualStateGroup> groups) =>
		host.SetValue(VisualStateGroupsProperty, groups);

	/// <summary>
	/// Transition <paramref name="control"/> to the state named <paramref name="stateName"/>. Returns false when no group
	/// contains that state. The groups are read from the control's template root (falling back to the control itself when
	/// it has no template).
	/// <para>
	/// As WinUI's <c>ChangeVisualState</c> does, with no transition, or one that takes no time, the state's setters are
	/// applied, where an animation writes, and then its storyboard begins, so an animation with no <c>From</c> starts from
	/// a setter's value and an animation of a property a setter sets wins. A setter applied takes its property over from
	/// any other storyboard animating it, and from any other setter, as an animation begun takes it over from a setter. Then
	/// the state left is left: its storyboards stop, releasing what they hold, and its setters are released, except a
	/// property the state entered sets too, by setter or animation, which never shows its own value in between, and one
	/// another group's setter or storyboard has taken over since, which is left to it. So an animation of the state entered
	/// with no <c>From</c> and no setter of its own starts from the value the state left shows. A state that can't be
	/// entered (a setter that can't be set, or a storyboard that can't begin: one reaching a sealed built-in brush, or
	/// starting from a size left Auto) throws before anything changes, and the group stays in the state it was in, still
	/// applied; through a transition too, whose storyboards are checked with the state's before any begins.
	/// </para>
	/// <para>
	/// With <paramref name="useTransitions"/> and a clock, the group's <see cref="VisualTransition"/> that best matches the
	/// change is used. One that takes time runs its storyboard and one generated for it, which animates each property the
	/// change moves from where it is to where the state entered puts it, setter values included; the state entered's setters
	/// and storyboard wait until both have run, while the state left's storyboards stop at once and its setters are
	/// released, except those of a property the transition or the state entered sets. The group is in the state entered
	/// from the start, as in WinUI: another change cuts the transition short, and goes on from what it shows.
	/// </para>
	/// <para>
	/// With transitions, the state entered shows its first frame before this returns, as WinUI's does, so a property it sets
	/// at once reads and draws its new value with no tick between; without them, or with no clock, its storyboard shows
	/// its end values at once. As in WinUI, going to the state a group is already in does nothing and returns true: a
	/// storyboard still running carries on rather than starting again, so code may set every group's state whenever
	/// anything changes. Without transitions, a timed transition to that state still under way finishes at once.
	/// </para>
	/// </summary>
	public static bool GoToState(Control control, string stateName, bool useTransitions)
	{
		var host = control.GetTemplateRoot() ?? control;
		var groups = host.GetValue(VisualStateGroupsProperty);
		if (groups is null)
			return false;

		foreach (var group in groups)
		{
			// Indexed: a state change runs on every hover, and a foreach over the IList would box an enumerator.
			VisualState? target = null;
			var states = group.States;
			for (var i = 0; i < states.Count; i++)
			{
				if (states[i].Name == stateName)
				{
					target = states[i];
					break;
				}
			}
			if (target is null)
				continue;
			if (ReferenceEquals(group.CurrentState, target))
			{
				// Already in it, or on the way: its storyboard carries on, or keeps holding, untouched.
				if (!useTransitions && group.ContextIfAny?.Transition is { } running)
					FinishTransition(running, skipToFill: true);
				return true;
			}

			var clock = control.Clock;
			var transition = useTransitions && clock is not null ? TransitionFor(group, group.CurrentState, target) : null;
			if (transition is null || transition.TakesNoTime)
				ChangeAtOnce(group, target, transition, clock, useTransitions);
			else
				ChangeThrough(group, target, transition, clock!);
			return true;
		}

		return false;
	}

	/// <summary>
	/// Leave every group's current state on <paramref name="host"/>, stopping what each runs through the clock it ran on and
	/// releasing what its setters set, and cutting short a transition under way, as a control does when its template is
	/// replaced: a state of the old template may hold a property of the control itself, or of an object reached through a
	/// path that outlives the template, such as a shared brush. The host is the old template's root, or the control itself
	/// when it showed the states of its own groups with no template realized.
	/// </summary>
	internal static void LeaveAll(UIElement host)
	{
		var groups = host.GetValue(VisualStateGroupsProperty);
		if (groups is null)
			return;
		foreach (var group in groups)
		{
			if (group.ContextIfAny is { } context)
			{
				CutShort(context);
				foreach (var storyboard in context.Active)
					Stop(storyboard, group.CurrentClock, keep: null);
				context.Active.Clear();
				foreach (var setter in context.Applied)
					Release(setter, context.AppliedOn);
				context.Applied.Clear();
				context.AppliedOn = null;
			}
			group.CurrentState = null;
			group.CurrentClock = null;
		}
	}

	// The group's transition for a change from `from` to `to`, as WinUI's VisualStateManager::GetTransition picks it: one
	// naming both scores best, then one naming only the state entered, then one naming only the state left, the first
	// listed among equals; one that names another of the group's states, at either end, isn't for this change, and a name
	// matching none of them is no constraint. Names are compared ignoring case, as WinUI's are. One naming neither is the
	// default, the last listed, taken when no other matches.
	private static VisualTransition? TransitionFor(VisualStateGroup group, VisualState? from, VisualState to)
	{
		VisualTransition? best = null, fallback = null;
		var bestScore = -1;
		var transitions = group.Transitions;
		for (var i = 0; i < transitions.Count; i++)
		{
			var transition = transitions[i];
			if (string.IsNullOrEmpty(transition.From) && string.IsNullOrEmpty(transition.To))
			{
				fallback = transition;
				continue;
			}
			var score = -1;
			if (from is not null && Names(transition.From, from))
				score += 1;
			else if (NamesAState(group, transition.From))
				continue;
			if (Names(transition.To, to))
				score += 2;
			else if (NamesAState(group, transition.To))
				continue;
			if (score > bestScore)
			{
				bestScore = score;
				best = transition;
			}
		}
		return best ?? fallback;
	}

	private static bool Names(string? name, VisualState state) =>
		!string.IsNullOrEmpty(name) && string.Equals(name, state.Name, StringComparison.OrdinalIgnoreCase);

	private static bool NamesAState(VisualStateGroup group, string? name)
	{
		if (string.IsNullOrEmpty(name))
			return false;
		var states = group.States;
		for (var i = 0; i < states.Count; i++)
		{
			if (Names(name, states[i]))
				return true;
		}
		return false;
	}

	// Enter `target` with no transition, or with one that takes no time, as WinUI's ChangeVisualState does: the transition's
	// storyboard begins, then the state's setters are applied and its storyboard begins, each showing its first frame at
	// once. A storyboard that can't begin puts back what the setters wrote, and changes nothing. The transition's storyboard
	// takes over what it animates as it begins, which nothing can put back, so the state's is checked before it, as it will
	// begin: an animation with no From starts from the value a setter of the state gives it, or the transition's storyboard.
	private static void ChangeAtOnce(VisualStateGroup group, VisualState target, VisualTransition? transition, AnimationClock? clock, bool useTransitions)
	{
		var context = group.Context;
		Resolve(target, context.Entering);
		var next = target.Storyboard;
		var own = transition?.Storyboard;
		context.Beginning.Clear();
		context.Targets.Clear();

		if (own is not null)
		{
			try
			{
				if (next is not null)
				{
					AddTargets(own, ofTransition: true, context.Targets);
					clock!.Check(next, startsGiven: context);
					context.Targets.Clear();
				}
				clock!.BeginShowingFirstFrame(own);
			}
			catch
			{
				context.Targets.Clear();
				context.Entering.Clear();
				throw;
			}
			context.Beginning.Add(own);
		}
		Apply(context.Entering, save: true);
		try
		{
			if (next is not null)
			{
				if (clock is null)
					SnapToEnd(next);
				else if (useTransitions)
					clock.BeginShowingFirstFrame(next);
				else
					clock.SkipToFill(next);
				context.Beginning.Add(next);
			}
		}
		catch
		{
			Restore(context.Entering);
			context.Entering.Clear();
			if (own is not null)
				clock!.Stop(own);
			context.Beginning.Clear();
			throw;
		}
		foreach (var setter in context.Entering)
			setter.Binding.DiscardSaved();
		TakeOver(context.Entering, next, clock);

		Leave(group, context, clock);
		(context.Applied, context.Entering) = (context.Entering, context.Applied);
		context.AppliedOn = clock;
		context.Entering.Clear();
		(context.Active, context.Beginning) = (context.Beginning, context.Active);
		context.Beginning.Clear();
		group.CurrentState = target;
		group.CurrentClock = context.Active.Count == 0 ? null : clock;
	}

	// Enter `target` through a transition that takes time: its storyboard, and one generated from what the group shows now
	// to what the state entered will (GeneratedTransition), begin now, and the state's setters and storyboard once they have
	// run (FinishTransition). Every storyboard is checked before any begins, since each takes over what it animates as it
	// begins, which nothing can put back: the transition's two from what their properties show now, which neither changes
	// for the other as they animate none in common, and the state's as it will begin, from what the transition and the
	// state's setters give it. So one that can't begin throws before anything changes, and little is left to throw as the
	// transition finishes.
	private static void ChangeThrough(VisualStateGroup group, VisualState target, VisualTransition transition, AnimationClock clock)
	{
		var context = group.Context;
		Resolve(target, context.Entering);
		var next = target.Storyboard;
		var own = transition.Storyboard;
		context.Beginning.Clear();
		context.Targets.Clear();
		Storyboard generated;
		try
		{
			AddTargets(next, ofTransition: false, context.Targets);
			AddTargets(own, ofTransition: true, context.Targets);
			generated = context.Generated.Build(transition, context, group.CurrentClock);
			if (next is not null)
				clock.Check(next, startsGiven: context);
			if (own is not null)
				clock.Check(own, startsGiven: null);
			clock.Check(generated, startsGiven: null);
			if (own is not null)
			{
				clock.BeginShowingFirstFrame(own);
				context.Beginning.Add(own);
			}
			clock.BeginShowingFirstFrame(generated);
			context.Beginning.Add(generated);
		}
		catch
		{
			if (own is not null && context.IsBeginning(own))
				clock.Stop(own);
			context.Beginning.Clear();
			context.Targets.Clear();
			context.Entering.Clear();
			throw;
		}

		// The state left's setters stay where the transition, or the state entered, sets their properties; the state entered's
		// wait for the transition.
		Leave(group, context, clock);
		(context.Pending, context.Entering) = (context.Entering, context.Pending);
		context.Entering.Clear();
		context.Targets.Clear();
		(context.Active, context.Beginning) = (context.Beginning, context.Active);
		context.Beginning.Clear();
		var run = context.Run ??= new VisualTransitionRun(group);
		run.Start(target, own, generated, transition.GeneratedDuration.TotalSeconds, clock);
		context.Transition = run;
		clock.AddTransition(run);
		group.CurrentState = target;
		group.CurrentClock = clock;
	}

	/// <summary>
	/// Enter the state a timed transition was going to, now that it has run, as WinUI's <c>FinishVisualTransition</c> does:
	/// the state's setters are applied, its storyboard begins, at its first frame or with <paramref name="skipToFill"/> at its
	/// end, and then the transition's storyboards stop, releasing what neither took over. Nothing, for a transition another
	/// change has cut short. The setters' paths are walked again, so one that reaches through an object replaced while the
	/// transition ran sets the one there now. A setter that can't be set now, or a storyboard that can't begin, throws, from
	/// the frame that finishes the transition, with the state entered without it and the transition's storyboards stopped all
	/// the same; the checks <see cref="GoToState"/> makes as the transition starts leave little that can.
	/// </summary>
	internal static void FinishTransition(VisualTransitionRun run, bool skipToFill)
	{
		var group = run.Group;
		var context = group.Context;
		if (!ReferenceEquals(context.Transition, run))
			return;
		context.Transition = null;
		var clock = run.Clock;
		clock.RemoveTransition(run);

		context.Beginning.Clear();
		var next = run.State.Storyboard;
		var resolved = false;
		try
		{
			Resolve(run.State, context.Pending);
			resolved = true;
			Apply(context.Pending, save: false);
			(context.Applied, context.Pending) = (context.Pending, context.Applied);
			context.AppliedOn = clock;
			if (next is not null)
			{
				if (skipToFill)
					clock.SkipToFill(next);
				else
					clock.BeginShowingFirstFrame(next);
				context.Beginning.Add(next);
			}
		}
		finally
		{
			if (!resolved)
			{
				// Entered without its setters, the state keeps none of the state left's either.
				for (var i = context.Applied.Count - 1; i >= 0; i--)
					Release(context.Applied[i], context.AppliedOn);
				context.Applied.Clear();
				context.AppliedOn = null;
			}
			context.Pending.Clear();
			TakeOver(context.Applied, next, clock);
			foreach (var storyboard in context.Active)
			{
				if (!context.IsBeginning(storyboard))
					clock.Stop(storyboard);
			}
			(context.Active, context.Beginning) = (context.Beginning, context.Active);
			context.Beginning.Clear();
			group.CurrentClock = context.Active.Count == 0 ? null : clock;
		}
	}

	// Bind each of the state's setters to the property its path reaches now and check its value, into `setters`; one that
	// can't be set throws, with nothing written.
	private static void Resolve(VisualState state, List<SetterValue> setters)
	{
		setters.Clear();
		var stateSetters = state.Setters;
		try
		{
			for (var i = 0; i < stateSetters.Count; i++)
				setters.Add(new SetterValue(stateSetters[i].Resolve(), stateSetters[i].Value));
		}
		catch
		{
			setters.Clear();
			throw;
		}
	}

	// Walk the path of each animation of a storyboard not yet begun, into `targets`, throwing for one that can't be walked or
	// that reaches one of Vysara's sealed built-in objects, which no animation may change, so a state whose storyboard waits
	// for a transition is refused before the transition starts. One whose delegates were set in code names no property to
	// walk to.
	private static void AddTargets(Storyboard? storyboard, bool ofTransition, List<Driven> targets)
	{
		if (storyboard is null)
			return;
		var children = storyboard.Children;
		for (var i = 0; i < children.Count; i++)
		{
			if (children[i] is AnimationTimeline { Target: { } target, TargetProperty: { } path } anim)
			{
				var (owner, property) = path.Resolve(target, interpolates: anim is not ObjectAnimationUsingKeyFrames);
				if (owner.IsSealed)
					throw new InvalidOperationException(
						$"Property path {path} reaches a {owner.GetType().Name} that is part of Vysara's built-in look, shared by " +
						"every control that shows it, which no animation can change; give the element one of its own to animate.");
				targets.Add(new Driven(owner, property, anim, ofTransition));
			}
		}
	}

	// Write each setter's value where an animation writes; with `save`, first record what is there, for Restore.
	private static void Apply(List<SetterValue> setters, bool save)
	{
		foreach (var setter in setters)
		{
			if (save)
				setter.Binding.SaveAnimated();
			setter.Binding.Write(setter.Value);
		}
	}

	// Put back what Apply(save: true) found, last first, so a property two setters wrote gets its first value back.
	private static void Restore(List<SetterValue> setters)
	{
		for (var i = setters.Count - 1; i >= 0; i--)
			setters[i].Binding.RestoreAnimated();
	}

	// Each setter takes its property over from any animation on the clock, except those of the state's own storyboard.
	private static void TakeOver(List<SetterValue> setters, Storyboard? except, AnimationClock? clock)
	{
		if (clock is null)
			return;
		foreach (var setter in setters)
			clock.TakeOver(setter.Binding, except);
	}

	// Leave the state before, once the state entered has begun: a timed transition still under way is cut short, its setters
	// never applied; each storyboard the group ran that isn't beginning again stops; and each setter applied is released,
	// except where the state entered sets its property too, by a setter, or an animation of a storyboard begun or still to
	// begin, as WinUI's SelectExistingPropertySettersToRemove keeps them, and except where another setter or an animation
	// has taken its property over since. A setter kept stays applied, among those a timed transition keeps. On the clock the
	// state entered began on, its animations and setters have taken over what they share; elsewhere, or for a state shown
	// with no clock, what the state entered sets is kept.
	private static void Leave(VisualStateGroup group, VisualStateGroupContext context, AnimationClock? clock)
	{
		CutShort(context);
		var previousClock = group.CurrentClock;
		var keep = previousClock is not null && ReferenceEquals(previousClock, clock) ? null : context;
		foreach (var storyboard in context.Active)
		{
			if (!context.IsBeginning(storyboard))
				Stop(storyboard, previousClock, keep);
		}
		var applied = context.Applied;
		for (var i = applied.Count - 1; i >= 0; i--)
		{
			var binding = applied[i].Binding;
			if (context.Keeps(binding.Owner, binding.Property))
				continue;
			Release(applied[i], context.AppliedOn);
			applied.RemoveAt(i);
		}
	}

	// Release a setter of a state left: through the clock it was applied on, which leaves alone a property another setter or
	// an animation has taken over since; applied with no clock, at once.
	private static void Release(SetterValue setter, AnimationClock? appliedOn)
	{
		if (appliedOn is null)
			setter.Binding.Release();
		else
			appliedOn.ReleaseSetter(setter.Binding);
	}

	// Drop a timed transition under way without finishing it: its storyboards are stopped as the group's, and its setters,
	// never applied, are forgotten.
	private static void CutShort(VisualStateGroupContext context)
	{
		if (context.Transition is not { } run)
			return;
		context.Transition = null;
		run.Clock.RemoveTransition(run);
		context.Pending.Clear();
	}

	// Stop a storyboard of a state left: through the clock it ran or held its values on, or, for one shown with no clock,
	// by releasing what it wrote; either way leaving alone each property `keep` keeps.
	private static void Stop(Storyboard storyboard, AnimationClock? clock, IKeepsProperties? keep)
	{
		if (clock is not null)
		{
			clock.StopExcept(storyboard, keep);
			return;
		}
		var children = storyboard.Children;
		for (var i = 0; i < children.Count; i++)
		{
			if (children[i] is AnimationTimeline anim && (keep is null || !keep.Keeps(anim.BoundOwner, anim.BoundProperty)))
				anim.ReleaseTarget();
		}
	}

	// Apply each animation's end value immediately — used when the control is detached from a host and has no clock, so
	// a state change is still observable in headless tests. Every animation is checked first, as one, so a storyboard that
	// can't begin changes nothing. Leaving the state releases the values directly.
	private static void SnapToEnd(Storyboard storyboard)
	{
		AnimationClock.CheckStart(storyboard);
		var children = storyboard.Children;
		for (var i = 0; i < children.Count; i++)
		{
			if (children[i] is AnimationTimeline anim)
			{
				anim.CaptureStart();
				anim.ApplyAt(1.0);
			}
		}
	}
}
