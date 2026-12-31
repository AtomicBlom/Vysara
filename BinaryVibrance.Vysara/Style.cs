namespace BinaryVibrance.Vysara;

/// <summary>
/// An ordered collection of <see cref="Setter"/>s applied to a <see cref="FrameworkElement"/> via the Style
/// rung of the DP precedence ladder. <see cref="BasedOn"/> forms a chain: base setters
/// apply first so derived setters override them. When replaced, the previous style's setters are cleared before
/// the new style is applied.
/// </summary>
public sealed class Style
{
	/// <summary>
	/// The type of element the style is for, as WinUI's <c>TargetType</c>. A style kept in a
	/// <see cref="ResourceDictionary"/> with no key (<see cref="ResourceDictionary.Add(Style)"/>) is that type's implicit
	/// style: every element of exactly that type under the dictionary's owner, with no <c>Style</c> of its own, takes it.
	/// </summary>
	public Type? TargetType
	{
		get;
		init
		{
			field = value;
			CheckBase();
		}
	}

	/// <summary>The style this one inherits from. Base setters apply before <see cref="Setters"/>. As in WinUI, it is for this
	/// style's <see cref="TargetType"/> or a base class of it, and making a style with any other throws. A style that names no
	/// type is for whatever its own base is for.</summary>
	/// <exception cref="ArgumentException">The base is for a type that is neither this style's nor a base class of
	/// it.</exception>
	public Style? BasedOn
	{
		get;
		init
		{
			field = value;
			CheckBase();
		}
	}

	/// <summary>The setters applied by this style (not including <see cref="BasedOn"/> setters).</summary>
	public IList<Setter> Setters { get; } = [];

	/// <summary>Apply all setters in this chain to <paramref name="target"/> (base-first so derived wins). Every setter's
	/// value is checked against its property before any is applied, so a value the target refuses throws and leaves it as it
	/// was.</summary>
	public void Apply(DependencyObject target)
	{
		Validate(target);
		ApplySetters(target);
	}

	/// <summary>Check every setter in this chain against <paramref name="target"/>, applying none: throws
	/// <see cref="ArgumentException"/> on a value its property refuses.</summary>
	internal void Validate(DependencyObject target)
	{
		BasedOn?.Validate(target);
		foreach (var s in Setters)
			s.Validate(target);
	}

	private void ApplySetters(DependencyObject target)
	{
		BasedOn?.ApplySetters(target);
		foreach (var s in Setters)
			s.Apply(target);
	}

	/// <summary>Clear all setters in this chain from <paramref name="target"/> (call before replacing with a new style).</summary>
	public void Clear(DependencyObject target)
	{
		BasedOn?.Clear(target);
		foreach (var s in Setters)
			s.Clear(target);
	}

	// The type this style is for: its own, or where it names none, its base's.
	private Type? StyledType => TargetType ?? BasedOn?.StyledType;

	// Checked as the style is made, when both types are settled for good, so that applying it needn't. An initialiser may give
	// the two properties in either order, and whichever comes second finds the other there.
	private void CheckBase()
	{
		if (TargetType is { } type && BasedOn?.StyledType is { } baseType && !baseType.IsAssignableFrom(type))
			throw new ArgumentException($"A style for {type} can't be based on a style for {baseType}, which is neither that type nor a base class of it.", nameof(BasedOn));
	}
}
