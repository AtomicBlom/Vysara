namespace BinaryVibrance.Vysara.Animation;

/// <summary>
/// The storyboard a timed <see cref="VisualTransition"/> runs beside its own, as WinUI's
/// <c>DynamicTransitionStoryboardGenerator</c> makes it: an animation, over the transition's <c>GeneratedDuration</c> and
/// with its <c>GeneratedEasingFunction</c>, of each property the change moves, from where it is.
/// <list type="bullet">
/// <item>To the state entered: where one of its animations starts (its <c>From</c>, else its <c>To</c>, or a keyframe
/// animation's first key) or the value one of its setters sets.</item>
/// <item>Back from the state left: a property one of its animations or setters set, which the state entered doesn't, goes
/// back to the property's own value.</item>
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
/// </summary>
internal static class GeneratedTransition
{
	private enum Kind { None, Number, Color, Point }

	/// <summary>Build the storyboard for <paramref name="transition"/>: from the storyboards the group runs now,
	/// <paramref name="current"/>, and its setters applied, <paramref name="currentSetters"/>, to the state whose setters
	/// are <paramref name="entering"/>, whose storyboard's and the transition storyboard's animations will drive
	/// <paramref name="targets"/>.</summary>
	public static Storyboard Build(VisualTransition transition, List<Storyboard> current, List<SetterValue> currentSetters,
		List<Driven> targets, List<SetterValue> entering)
	{
		var generated = new Storyboard();
		var moved = new List<(DependencyObject Owner, IAnimationTarget Property)>();
		var duration = transition.GeneratedDuration;
		var easing = transition.GeneratedEasingFunction;

		// To the state entered: its animations' starts, then its setters' values.
		foreach (var target in targets)
		{
			if (target.OfTransition || ByTransition(targets, target.Owner, target.Property) || Moved(moved, target.Owner, target.Property))
				continue;
			if (ToStart(target.Animation, Find(entering, target.Owner, target.Property), target.Owner, target.Property) is { } animation)
				Add(animation, target.Owner, target.Property);
		}
		foreach (var setter in entering)
		{
			var (owner, property) = (setter.Binding.Owner, setter.Binding.Property);
			if (!ByTransition(targets, owner, property) && !Moved(moved, owner, property) && ToValue(setter.Value, owner, property) is { } animation)
				Add(animation, owner, property);
		}

		// Back from the state left: what its animations and setters set that nothing above sets. A property one of its setters
		// sets goes back as the setter's, as WinUI's does.
		foreach (var storyboard in current)
		{
			foreach (var child in storyboard.Children)
			{
				if (child is AnimationTimeline { BoundOwner: { } owner, BoundProperty: { } property } anim
					&& !SetHere(targets, entering, owner, property) && Find(currentSetters, owner, property) is null && !Moved(moved, owner, property)
					&& Back(KindOf(anim), owner, property) is { } animation)
					Add(animation, owner, property);
			}
		}
		foreach (var setter in currentSetters)
		{
			var (owner, property) = (setter.Binding.Owner, setter.Binding.Property);
			if (!SetHere(targets, entering, owner, property) && !Moved(moved, owner, property) && Back(KindOf(property), owner, property) is { } animation)
				Add(animation, owner, property);
		}
		return generated;

		void Add(AnimationTimeline animation, DependencyObject owner, IAnimationTarget property)
		{
			animation.Duration = duration;
			animation.Target = owner;
			animation.TargetProperty = (DependencyProperty)property;
			switch (animation)
			{
				case DoubleAnimation d: d.EasingFunction = easing; break;
				case ColorAnimation c: c.EasingFunction = easing; break;
				case PointAnimation p: p.EasingFunction = easing; break;
			}
			generated.Children.Add(animation);
			moved.Add((owner, property));
		}
	}

	// To where an animation of the state entered starts: its From, else the value a setter of the state sets there, else its
	// To; a keyframe animation's first key, as WinUI's takes it. Nothing for an object animation.
	private static AnimationTimeline? ToStart(AnimationTimeline anim, SetterValue? setter, DependencyObject owner, IAnimationTarget property) => anim switch
	{
		DoubleAnimation d when (d.From ?? Number(setter?.Value) ?? d.To) is { } to => ToNumber(to, owner, property),
		DoubleAnimationUsingKeyFrames { KeyFrames.Count: > 0 } k => ToNumber(k.KeyFrames[0].Value, owner, property),
		ColorAnimation c when (c.From ?? setter?.Value as HdrColor? ?? c.To) is { } color && Animatable(property) => new ColorAnimation { To = color },
		PointAnimation p when (p.From ?? setter?.Value as Point? ?? p.To) is { } point && Animatable(property) => new PointAnimation { To = point },
		_ => null,
	};

	// To a setter's value, for a number, a colour or a point.
	private static AnimationTimeline? ToValue(object? value, DependencyObject owner, IAnimationTarget property) => value switch
	{
		float or double => ToNumber(Number(value)!.Value, owner, property),
		HdrColor color when Animatable(property) => new ColorAnimation { To = color },
		Point point when Animatable(property) => new PointAnimation { To = point },
		_ => null,
	};

	// Back to the property's own value, what it shows once nothing animates it, for a number, a colour or a point.
	private static AnimationTimeline? Back(Kind kind, DependencyObject owner, IAnimationTarget property) => kind switch
	{
		Kind.Number when property is IAnimationTarget<float> single => ToNumber(single.ReadUnanimated(owner), owner, property),
		Kind.Number when property is IAnimationTarget<double> number => ToNumber(number.ReadUnanimated(owner), owner, property),
		Kind.Color when property is IAnimationTarget<HdrColor> color && Animatable(property) => new ColorAnimation { To = color.ReadUnanimated(owner) },
		Kind.Point when property is IAnimationTarget<Point> point && Animatable(property) => new PointAnimation { To = point.ReadUnanimated(owner) },
		_ => null,
	};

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
	private static DoubleAnimation? ToNumber(double to, DependencyObject owner, IAnimationTarget property)
	{
		double now;
		if (property is IAnimationTarget<float> single)
			now = single.Read(owner);
		else if (property is IAnimationTarget<double> number)
			now = number.Read(owner);
		else
			return null;
		if (!Animatable(property) || !double.IsFinite(to))
			return null;
		return double.IsFinite(now) ? new DoubleAnimation { To = to } : new DoubleAnimation { From = to, To = to };
	}

	private static double? Number(object? value) => value switch
	{
		float single => single,
		double number => number,
		_ => null,
	};

	private static bool Animatable(IAnimationTarget property) => property is DependencyProperty { IsAnimatable: true };

	// Whether the transition's own storyboard animates the property.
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

	private static bool Moved(List<(DependencyObject Owner, IAnimationTarget Property)> moved, DependencyObject owner, IAnimationTarget property)
	{
		foreach (var (o, p) in moved)
		{
			if (ReferenceEquals(o, owner) && ReferenceEquals(p, property))
				return true;
		}
		return false;
	}
}
