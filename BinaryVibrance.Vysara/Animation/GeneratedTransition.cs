namespace BinaryVibrance.Vysara.Animation;

/// <summary>
/// The storyboard a timed <see cref="VisualTransition"/> runs beside its own, as WinUI's
/// <c>DynamicTransitionStoryboardGenerator</c> makes it: an animation, over the transition's <c>GeneratedDuration</c> and
/// with its <c>GeneratedEasingFunction</c>, of each property the change moves, from where it is.
/// <list type="bullet">
/// <item>To the state entered: where one of its animations starts (its <c>From</c>, else its <c>To</c>, or a keyframe
/// animation's first key) or the value one of its setters sets.</item>
/// <item>Back from the state left: a property one of its animations or setters set, which the state entered doesn't, goes
/// back to the property's own value; not one another storyboard or setter has since taken over, which keeps it.</item>
/// </list>
/// A property the transition's own storyboard animates is left to it, and one the state entered sets takes the state
/// entered's value rather than going back. Numbers, colours and points are animated, as WinUI's generator animates doubles,
/// colours and points; an object animation's property, or a setter's of any other type, changes when the transition has run.
/// <para>
/// Where an animation and a setter of the state entered set one property, the generated animation goes to the value the
/// property shows as the state begins: the animation's <c>From</c>, else the setter's value, which an animation with no
/// <c>From</c> starts from. WinUI generates an animation for each.
/// </para>
/// <para>
/// WinUI gives a generated animation of a property that relayouts (a dependent animation, such as of <c>Width</c>) no
/// duration, so it jumps; Vysara runs every animation, as it does those with no <c>EnableDependentAnimation</c>, so it
/// animates them all over the generated duration. A number with no value to start from (a size left Auto) jumps.
/// </para>
/// <para>
/// Each group has one of these, which keeps two storyboards and reuses their animations, so a timed transition allocates
/// nothing once warm: a change builds into the storyboard the group isn't running, since one that cuts a transition short
/// takes its properties over from the storyboard that transition runs, and an animation that drove a property before is
/// taken for it again, bound to it already.
/// </para>
/// </summary>
internal sealed class GeneratedTransition
{
	private enum Kind { None, Number, Color, Point }

	private readonly Storyboard _first = new(), _second = new();

	// The animations of the storyboard being built, from the last time it was built, free to be taken again.
	private readonly List<DoubleAnimation> _numbers = [];
	private readonly List<ColorAnimation> _colors = [];
	private readonly List<PointAnimation> _points = [];

	// The storyboard and the transition being built, for Add.
	private Storyboard _building = null!;
	private VisualTransition _transition = null!;

	/// <summary>Build the storyboard for <paramref name="transition"/>: from what the group runs now
	/// (<see cref="VisualStateGroupContext.Active"/>, on <paramref name="ranOn"/>, its clock, or with none) and has applied
	/// (<see cref="VisualStateGroupContext.Applied"/>), to the state whose setters are
	/// <see cref="VisualStateGroupContext.Entering"/>, whose storyboard's and the transition storyboard's animations will
	/// drive the <see cref="VisualStateGroupContext.Targets"/>. Each property the storyboard animates is added to the
	/// targets as the transition's.</summary>
	public Storyboard Build(VisualTransition transition, VisualStateGroupContext context, AnimationClock? ranOn)
	{
		var generated = context.IsActive(_first) ? _second : _first;
		TakeBack(generated);
		(_building, _transition) = (generated, transition);
		var targets = context.Targets;
		var entering = context.Entering;
		var currentSetters = context.Applied;
		try
		{
			// To the state entered: its animations' starts, then its setters' values.
			for (int i = 0, count = targets.Count; i < count; i++)
			{
				var target = targets[i];
				if (!target.OfTransition && !ByTransition(targets, target.Owner, target.Property))
					ToStart(target.Animation, Find(entering, target.Owner, target.Property), target.Owner, target.Property, targets);
			}
			foreach (var setter in entering)
			{
				var (owner, property) = (setter.Binding.Owner, setter.Binding.Property);
				if (!ByTransition(targets, owner, property))
					ToValue(setter.Value, owner, property, targets);
			}

			// Back from the state left: what its animations and setters set that nothing above sets, and that they still hold,
			// as no other setter or animation has taken it over since. A property one of its setters sets goes back as the
			// setter's, as WinUI's does.
			var current = context.Active;
			for (var s = 0; s < current.Count; s++)
			{
				var children = current[s].Children;
				for (var c = 0; c < children.Count; c++)
				{
					if (children[c] is AnimationTimeline { BoundOwner: { } owner, BoundProperty: { } property } anim
						&& (ranOn is null || ranOn.Drives(current[s], c))
						&& !SetHere(targets, entering, owner, property) && Find(currentSetters, owner, property) is null)
						Back(KindOf(anim), owner, property, targets);
				}
			}
			foreach (var setter in currentSetters)
			{
				var (owner, property) = (setter.Binding.Owner, setter.Binding.Property);
				if ((context.AppliedOn is not { } appliedOn || appliedOn.Holds(setter.Binding)) && !SetHere(targets, entering, owner, property))
					Back(KindOf(property), owner, property, targets);
			}
			return generated;
		}
		finally
		{
			(_building, _transition) = (null!, null!);
		}
	}

	// Free the animations of a storyboard built before, which has stopped, for this build to take again.
	private void TakeBack(Storyboard storyboard)
	{
		var children = storyboard.Children;
		for (var i = 0; i < children.Count; i++)
		{
			switch (children[i])
			{
				case DoubleAnimation d: _numbers.Add(d); break;
				case ColorAnimation c: _colors.Add(c); break;
				case PointAnimation p: _points.Add(p); break;
			}
		}
		children.Clear();
	}

	// To where an animation of the state entered starts: its From, else the value a setter of the state sets there, else its
	// To; a keyframe animation's first key, as WinUI's takes it. Nothing for an object animation.
	private void ToStart(AnimationTimeline anim, SetterValue? setter, DependencyObject owner, IAnimationTarget property, List<Driven> targets)
	{
		switch (anim)
		{
			case DoubleAnimation d when (d.From ?? Number(setter?.Value) ?? d.To) is { } to:
				ToNumber(to, owner, property, targets);
				break;
			case DoubleAnimationUsingKeyFrames { KeyFrames.Count: > 0 } k:
				ToNumber(k.KeyFrames[0].Value, owner, property, targets);
				break;
			case ColorAnimation c when (c.From ?? setter?.Value as HdrColor? ?? c.To) is { } color:
				ToColor(color, owner, property, targets);
				break;
			case PointAnimation p when (p.From ?? setter?.Value as Point? ?? p.To) is { } point:
				ToPoint(point, owner, property, targets);
				break;
		}
	}

	// To a setter's value, for a number, a colour or a point.
	private void ToValue(object? value, DependencyObject owner, IAnimationTarget property, List<Driven> targets)
	{
		switch (value)
		{
			case float or double:
				ToNumber(Number(value)!.Value, owner, property, targets);
				break;
			case HdrColor color:
				ToColor(color, owner, property, targets);
				break;
			case Point point:
				ToPoint(point, owner, property, targets);
				break;
		}
	}

	// Back to the property's own value, what it shows once nothing animates it, for a number, a colour or a point.
	private void Back(Kind kind, DependencyObject owner, IAnimationTarget property, List<Driven> targets)
	{
		switch (kind)
		{
			case Kind.Number when property is IAnimationTarget<float> single:
				ToNumber(single.ReadUnanimated(owner), owner, property, targets);
				break;
			case Kind.Number when property is IAnimationTarget<double> number:
				ToNumber(number.ReadUnanimated(owner), owner, property, targets);
				break;
			case Kind.Color when property is IAnimationTarget<HdrColor> color:
				ToColor(color.ReadUnanimated(owner), owner, property, targets);
				break;
			case Kind.Point when property is IAnimationTarget<Point> point:
				ToPoint(point.ReadUnanimated(owner), owner, property, targets);
				break;
		}
	}

	// What an animation of the state left animates, as WinUI's generator takes it from the animation's type.
	private static Kind KindOf(AnimationTimeline anim) => anim switch
	{
		DoubleAnimation or DoubleAnimationUsingKeyFrames => Kind.Number,
		ColorAnimation => Kind.Color,
		PointAnimation => Kind.Point,
		_ => Kind.None,
	};

	// What a setter's property holds.
	private static Kind KindOf(IAnimationTarget property) => property switch
	{
		IAnimationTarget<float> or IAnimationTarget<double> => Kind.Number,
		IAnimationTarget<HdrColor> => Kind.Color,
		IAnimationTarget<Point> => Kind.Point,
		_ => Kind.None,
	};

	// An animation of a number to `to`. One with no number to start from (a size left Auto) jumps there, since an
	// animation from Auto can't begin; nothing goes to Auto, which can't be animated to.
	private void ToNumber(double to, DependencyObject owner, IAnimationTarget property, List<Driven> targets)
	{
		double now;
		if (property is IAnimationTarget<float> single)
			now = single.Read(owner);
		else if (property is IAnimationTarget<double> number)
			now = number.Read(owner);
		else
			return;
		if (!Animatable(property) || !double.IsFinite(to))
			return;
		var animation = Take(_numbers, owner, property);
		animation.From = double.IsFinite(now) ? null : to;
		animation.To = to;
		animation.EasingFunction = _transition.GeneratedEasingFunction;
		Add(animation, owner, property, targets);
	}

	private void ToColor(HdrColor to, DependencyObject owner, IAnimationTarget property, List<Driven> targets)
	{
		if (!Animatable(property))
			return;
		var animation = Take(_colors, owner, property);
		animation.From = null;
		animation.To = to;
		animation.EasingFunction = _transition.GeneratedEasingFunction;
		Add(animation, owner, property, targets);
	}

	private void ToPoint(Point to, DependencyObject owner, IAnimationTarget property, List<Driven> targets)
	{
		if (!Animatable(property))
			return;
		var animation = Take(_points, owner, property);
		animation.From = null;
		animation.To = to;
		animation.EasingFunction = _transition.GeneratedEasingFunction;
		Add(animation, owner, property, targets);
	}

	// A free animation for the property: one that drove it before, bound to it already, else another, or a new one, pointed
	// at it.
	private static T Take<T>(List<T> free, DependencyObject owner, IAnimationTarget property) where T : AnimationTimeline, new()
	{
		var at = free.Count - 1;
		for (var i = 0; i < free.Count; i++)
		{
			if (ReferenceEquals(free[i].BoundOwner, owner) && ReferenceEquals(free[i].BoundProperty, property))
			{
				at = i;
				break;
			}
		}
		T animation;
		if (at < 0)
			animation = new T();
		else
		{
			animation = free[at];
			free[at] = free[^1];
			free.RemoveAt(free.Count - 1);
		}
		if (!ReferenceEquals(animation.Target, owner) || animation.BoundProperty is null || !ReferenceEquals(animation.BoundProperty, property))
		{
			animation.Target = owner;
			animation.TargetProperty = (DependencyProperty)property;
		}
		return animation;
	}

	// Into the storyboard being built, over the generated duration; its property becomes one of the transition's targets.
	private void Add(AnimationTimeline animation, DependencyObject owner, IAnimationTarget property, List<Driven> targets)
	{
		animation.Duration = _transition.GeneratedDuration;
		_building.Children.Add(animation);
		targets.Add(new Driven(owner, property, animation, OfTransition: true));
	}

	private static double? Number(object? value) => value switch
	{
		float single => single,
		double number => number,
		_ => null,
	};

	private static bool Animatable(IAnimationTarget property) => property is DependencyProperty { IsAnimatable: true };

	// Whether the transition animates the property: its own storyboard, or the one being built.
	private static bool ByTransition(List<Driven> targets, DependencyObject owner, IAnimationTarget property)
	{
		foreach (var target in targets)
		{
			if (target.OfTransition && target.Is(owner, property))
				return true;
		}
		return false;
	}

	// Whether the transition, or the state entered by an animation or a setter, sets the property.
	private static bool SetHere(List<Driven> targets, List<SetterValue> entering, DependencyObject owner, IAnimationTarget property)
	{
		foreach (var target in targets)
		{
			if (target.Is(owner, property))
				return true;
		}
		return Find(entering, owner, property) is not null;
	}

	private static SetterValue? Find(List<SetterValue> setters, DependencyObject owner, IAnimationTarget property)
	{
		foreach (var setter in setters)
		{
			if (setter.Binding.Drives(owner, property))
				return setter;
		}
		return null;
	}
}
