namespace BinaryVibrance.Vysara.Animation;

/// <summary>
/// One named look a control can be in — e.g. <c>Normal</c>, <c>PointerOver</c>, <c>Pressed</c>.
/// Entering the state applies its <see cref="Setters"/> and then runs its <see cref="Storyboard"/>, as WinUI's does; a state
/// with neither is the resting/default look.
/// </summary>
public sealed class VisualState
{
	/// <summary>The state name matched by <see cref="VisualStateManager.GoToState"/>.</summary>
	public required string Name { get; init; }

	/// <summary>The storyboard run when this state is entered; null means "no animation" (the base look).</summary>
	public Storyboard? Storyboard { get; init; }

	/// <summary>The setters applied while the state is current, as WinUI's <c>VisualState.Setters</c>: applied as it is entered,
	/// before its <see cref="Storyboard"/> begins, and released when it is left, except a property the state entered sets too.</summary>
	public IList<VisualStateSetter> Setters { get; } = [];
}
