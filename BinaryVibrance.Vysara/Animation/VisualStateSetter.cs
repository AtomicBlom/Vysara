namespace BinaryVibrance.Vysara.Animation;

/// <summary>
/// One of a <see cref="VisualState"/>'s <see cref="VisualState.Setters"/>, as WinUI's
/// <c>&lt;Setter Target="Name.Property" Value="…" /&gt;</c> in <c>&lt;VisualState.Setters&gt;</c>: while its state is current, the
/// property <see cref="TargetProperty"/> reaches from <see cref="Target"/> shows <see cref="Value"/>.
/// <para>
/// As in WinUI the value is written where an animation writes, above the property's local value, so leaving the state
/// shows the property's own value again, and <see cref="VisualStateManager"/> applies a state's setters before it begins
/// the state's storyboard: an animation of a property a setter sets starts from the setter's value when it has no
/// <c>From</c>, and wins. A setter applied takes its property over from any other storyboard animating it, which then
/// leaves it alone, and from any other setter; in turn, another setter, or an animation begun, takes it over from this
/// one, and leaving this one's state then leaves the property to it. With a timed <see cref="VisualTransition"/> the
/// setters wait until the transition has run.
/// </para>
/// <para>
/// The path is walked as the state is entered, as an animation's is as it begins, so a setter reaching through an object
/// (<c>(Border.Background).(SolidColorBrush.Color)</c>) sets the object there then. The value must be of the property's
/// type, or null where it takes null: the XAML generator converts it at compile time, as it does an object keyframe's. One
/// that is not, one the property's own validation refuses, a path that can't be walked, or an object that is part of
/// Vysara's sealed built-in look, throws as the state is entered, before anything changes.
/// </para>
/// </summary>
public sealed class VisualStateSetter
{
	// What the path reached the last time the state was entered, kept so entering it again allocates nothing.
	private ObjectBinding? _binding;

	/// <summary>The object the path starts from: the element WinUI's <c>Target="Name.Property"</c> names.</summary>
	public DependencyObject? Target { get; set; }

	/// <summary>The property set, reached from <see cref="Target"/>: the path after the element's name.</summary>
	public PropertyPath? TargetProperty { get; set; }

	/// <summary>The value the property shows while the state is current.</summary>
	public object? Value { get; set; }

	/// <summary>Walk the path to the property it reaches now and check <see cref="Value"/> against it, throwing when it
	/// can't be set. Nothing is written.</summary>
	internal ObjectBinding Resolve()
	{
		if (Target is null || TargetProperty is null)
			throw new InvalidOperationException("A VisualStateSetter needs a Target and a TargetProperty.");
		var (owner, property) = TargetProperty.Resolve(Target, interpolates: false);
		if (owner.IsSealed)
			throw new InvalidOperationException(
				$"A visual state's setter of {TargetProperty} reaches a {owner.GetType().Name} that is part of Vysara's built-in look, " +
				"shared by every control that shows it, which nothing may change; give the element one of its own to set.");
		var binding = _binding is { } bound && bound.Drives(owner, property) ? bound : property.BindObjects(owner);
		if (!binding.Accepts(Value))
			throw new InvalidOperationException(
				$"A visual state's setter cannot set {property.Name}, which holds a {property.ValueTypeName}, " +
				$"to {(Value is null ? "null" : "a " + Value.GetType().Name)}.");
		binding.Validate(Value);
		return _binding = binding;
	}
}
