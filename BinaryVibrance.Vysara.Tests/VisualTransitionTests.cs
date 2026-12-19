using System.Numerics;
using BinaryVibrance.Vysara.Animation;
using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Media;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// <see cref="VisualStateManager.GoToState"/> as WinUI's visual state manager runs it (<c>VisualStateManagerActuator</c>):
/// a state's setters applied before its storyboard begins, a setter taking its property over from any other storyboard,
/// what leaving a state keeps, and <see cref="VisualTransition"/>s: which one a change takes, the storyboard generated for a
/// timed one, moving each property from where it is to where the state entered puts it, setter values included, and the
/// state entered held back until it has run.
/// </summary>
public sealed class VisualTransitionTests
{
	private static readonly Vector2 Surface = new(100, 100);
	private static readonly HdrColor Red = new(1f, 0f, 0f, 1f);
	private static readonly HdrColor Blue = new(0f, 0f, 1f, 1f);
	private const float Tolerance = 1e-5f;

	// A control with a red background brush of its own and an empty group "G" for a test to fill, on a host's root unless
	// `attach` is false.
	private static (UIHost Host, ContentControl Control, VisualStateGroup Group) Rig(bool attach = true)
	{
		var host = new UIHost();
		var control = new ContentControl { Width = 20, Height = 20, Background = new SolidColorBrush(Red) };
		var group = new VisualStateGroup { Name = "G" };
		VisualStateManager.GetVisualStateGroups(control).Add(group);
		if (attach)
		{
			host.CreateRoot(UILayer.Default).Root.Content = control;
			host.Tick(0, 0f, Surface);
		}
		return (host, control, group);
	}

	private static VisualState State(string name, Storyboard? storyboard = null, params VisualStateSetter[] setters)
	{
		var state = new VisualState { Name = name, Storyboard = storyboard };
		foreach (var setter in setters)
			state.Setters.Add(setter);
		return state;
	}

	private static VisualStateSetter Setter(DependencyObject target, object? value, params DependencyProperty[] path) =>
		new() { Target = target, TargetProperty = new PropertyPath(path), Value = value };

	private static VisualStateSetter OpacitySetter(UIElement element, float value) => Setter(element, value, UIElement.OpacityProperty);

	private static Storyboard Fade(UIElement element, double to, double seconds, double? from = null) => new()
	{
		Children =
		{
			new DoubleAnimation
			{
				From = from, To = to, Duration = TimeSpan.FromSeconds(seconds), Target = element, TargetProperty = UIElement.OpacityProperty,
			},
		},
	};

	private static HdrColor BackgroundColor(Control control) => ((SolidColorBrush)control.Background!).Color;

	// Alert: the control faded to 0.2, its background blue through the brush it holds, and collapsed, all by setters.
	private static VisualState Alert(Control control) => State("Alert", null,
		OpacitySetter(control, 0.2f),
		Setter(control, Blue, Control.BackgroundProperty, SolidColorBrush.ColorProperty),
		Setter(control, Visibility.Collapsed, UIElement.VisibilityProperty));

	private static VisualTransition Transition(string? from, string? to, double seconds, Storyboard? storyboard = null) =>
		new() { From = from, To = to, GeneratedDuration = TimeSpan.FromSeconds(seconds), Storyboard = storyboard };

	// --- Setters ---

	[Test]
	public void A_states_setters_apply_before_its_storyboard_so_an_animation_with_no_From_starts_from_them()
	{
		var (host, control, group) = Rig();
		group.States.Add(State("Plain"));
		group.States.Add(State("Rising", Fade(control, to: 0.6, seconds: 1), OpacitySetter(control, 0.2f)));

		VisualStateManager.GoToState(control, "Rising", useTransitions: true).ShouldBeTrue();
		control.Opacity.ShouldBe(0.2f, Tolerance); // the animation's first frame, from the setter's value
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.4f, Tolerance);
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.6f, Tolerance);
		host.Tick(1, 0f, Surface);
		control.Opacity.ShouldBe(0.6f, Tolerance); // held

		VisualStateManager.GoToState(control, "Plain", useTransitions: true).ShouldBeTrue();
		control.Opacity.ShouldBe(1f);
	}

	[Test]
	[Arguments(true)]
	[Arguments(false)]
	public void Without_transitions_or_a_clock_a_state_shows_its_storyboards_end_over_its_setters(bool attach)
	{
		var (_, control, group) = Rig(attach);
		group.States.Add(State("Plain"));
		group.States.Add(State("Rising", Fade(control, to: 0.6, seconds: 1), OpacitySetter(control, 0.2f)));

		VisualStateManager.GoToState(control, "Rising", useTransitions: !attach).ShouldBeTrue();
		control.Opacity.ShouldBe(0.6f, Tolerance);
		VisualStateManager.GoToState(control, "Plain", useTransitions: !attach).ShouldBeTrue();
		control.Opacity.ShouldBe(1f);
	}

	/// <summary>As WinUI's setter releases control of an animation of its property when it is applied: a storyboard of
	/// another group fading the control no longer writes it, nor comes back once the setter is released.</summary>
	[Test]
	public void A_setter_takes_its_property_over_from_another_groups_storyboard()
	{
		var (host, control, fading) = Rig();
		fading.States.Add(State("Still"));
		fading.States.Add(State("Fading", Fade(control, to: 0, seconds: 1)));
		var marking = new VisualStateGroup { Name = "Marking" };
		marking.States.Add(State("Plain"));
		marking.States.Add(State("Marked", null, OpacitySetter(control, 0.8f)));
		VisualStateManager.GetVisualStateGroups(control).Add(marking);

		VisualStateManager.GoToState(control, "Fading", useTransitions: true).ShouldBeTrue();
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.5f, Tolerance);

		VisualStateManager.GoToState(control, "Marked", useTransitions: true).ShouldBeTrue();
		control.Opacity.ShouldBe(0.8f, Tolerance);
		host.Tick(0.25, 0f, Surface);
		control.Opacity.ShouldBe(0.8f, Tolerance);
		host.Tick(1, 0f, Surface);
		control.Opacity.ShouldBe(0.8f, Tolerance); // nor its end, once the fade has run

		VisualStateManager.GoToState(control, "Plain", useTransitions: true).ShouldBeTrue();
		control.Opacity.ShouldBe(1f);
		fading.CurrentState!.Name.ShouldBe("Fading");
	}

	/// <summary>
	/// Leaving a state keeps what it set where the state entered sets the property too, as WinUI's
	/// <c>SelectExistingPropertySettersToRemove</c> does: an animation with no From of the state entered starts from the
	/// value the state left's setter shows, and a setter of the state entered takes the property over from an animation of
	/// the state left.
	/// </summary>
	[Test]
	public void Leaving_a_state_keeps_a_property_the_state_entered_sets_too()
	{
		var (host, control, group) = Rig();
		group.States.Add(State("Plain"));
		group.States.Add(State("Low", null, OpacitySetter(control, 0.2f)));
		group.States.Add(State("Half", null, OpacitySetter(control, 0.5f)));
		group.States.Add(State("Rising", Fade(control, to: 1, seconds: 1)));

		VisualStateManager.GoToState(control, "Low", useTransitions: true).ShouldBeTrue();
		VisualStateManager.GoToState(control, "Rising", useTransitions: true).ShouldBeTrue();
		control.Opacity.ShouldBe(0.2f, Tolerance);
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.6f, Tolerance);

		VisualStateManager.GoToState(control, "Half", useTransitions: true).ShouldBeTrue();
		control.Opacity.ShouldBe(0.5f, Tolerance);
		host.Tick(0.25, 0f, Surface);
		control.Opacity.ShouldBe(0.5f, Tolerance); // Rising's fade, stopped, writes nothing more

		VisualStateManager.GoToState(control, "Low", useTransitions: true).ShouldBeTrue();
		control.Opacity.ShouldBe(0.2f, Tolerance);
		VisualStateManager.GoToState(control, "Plain", useTransitions: true).ShouldBeTrue();
		control.Opacity.ShouldBe(1f);
	}

	[Test]
	[Arguments(true, true)]
	[Arguments(false, true)]
	[Arguments(true, false)]
	public void A_setter_that_cannot_set_its_property_throws_and_changes_nothing(bool useTransitions, bool attach)
	{
		var (_, control, group) = Rig(attach);
		group.States.Add(State("Plain"));
		group.States.Add(State("Half", null, OpacitySetter(control, 0.5f)));
		group.States.Add(State("Wrong", null, OpacitySetter(control, 0.1f), Setter(control, 0.5f, UIElement.VisibilityProperty)));
		VisualStateManager.GoToState(control, "Half", useTransitions).ShouldBeTrue();

		Should.Throw<InvalidOperationException>(() => VisualStateManager.GoToState(control, "Wrong", useTransitions));

		group.CurrentState!.Name.ShouldBe("Half");
		control.Opacity.ShouldBe(0.5f, Tolerance);
		VisualStateManager.GoToState(control, "Plain", useTransitions).ShouldBeTrue();
		control.Opacity.ShouldBe(1f); // Half is still applied, and released when left
	}

	/// <summary>A state whose storyboard can't begin (here, a MaxWidth animation with no From, from its infinite default)
	/// throws once its setters have been applied: they are put back as they were, the state being left's included.</summary>
	[Test]
	[Arguments(true, true)]
	[Arguments(false, true)]
	[Arguments(true, false)]
	public void A_state_whose_storyboard_cannot_begin_puts_back_what_its_setters_set(bool useTransitions, bool attach)
	{
		var (_, control, group) = Rig(attach);
		group.States.Add(State("Plain"));
		group.States.Add(State("Half", null, OpacitySetter(control, 0.5f)));
		var broken = new Storyboard
		{
			Children = { new DoubleAnimation { To = 50, Duration = TimeSpan.FromSeconds(1), Target = control, TargetProperty = FrameworkElement.MaxWidthProperty } },
		};
		group.States.Add(State("Broken", broken, OpacitySetter(control, 0.2f), Setter(control, Visibility.Collapsed, UIElement.VisibilityProperty)));

		Should.Throw<InvalidOperationException>(() => VisualStateManager.GoToState(control, "Broken", useTransitions));
		group.CurrentState.ShouldBeNull();
		control.Opacity.ShouldBe(1f);
		control.Visibility.ShouldBe(Visibility.Visible);

		VisualStateManager.GoToState(control, "Half", useTransitions).ShouldBeTrue();
		Should.Throw<InvalidOperationException>(() => VisualStateManager.GoToState(control, "Broken", useTransitions));
		group.CurrentState!.Name.ShouldBe("Half");
		control.Opacity.ShouldBe(0.5f, Tolerance);
		control.Visibility.ShouldBe(Visibility.Visible);
		VisualStateManager.GoToState(control, "Plain", useTransitions).ShouldBeTrue();
		control.Opacity.ShouldBe(1f);
	}

	// --- Transitions ---

	/// <summary>
	/// A timed transition holds the state entered's setters back until it has run, animating what they set from where it is
	/// to their values: the opacity and the brush's colour move over the generated duration, and the visibility, which can't
	/// be animated, changes as the transition ends. The group is in the state entered from the start, as in WinUI.
	/// </summary>
	[Test]
	public void A_timed_transition_animates_to_the_setters_of_the_state_entered_and_applies_them_once_it_has_run()
	{
		var (host, control, group) = Rig();
		group.States.Add(State("Calm"));
		group.States.Add(Alert(control));
		group.Transitions.Add(Transition("Calm", "Alert", 1));
		VisualStateManager.GoToState(control, "Calm", useTransitions: false).ShouldBeTrue();

		VisualStateManager.GoToState(control, "Alert", useTransitions: true).ShouldBeTrue();
		group.CurrentState!.Name.ShouldBe("Alert");
		control.Opacity.ShouldBe(1f, Tolerance);
		BackgroundColor(control).ShouldBe(Red);
		control.Visibility.ShouldBe(Visibility.Visible);

		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.6f, Tolerance);
		BackgroundColor(control).ShouldBe(new HdrColor(0.5f, 0f, 0.5f, 1f));
		control.Visibility.ShouldBe(Visibility.Visible);

		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.2f, Tolerance);
		BackgroundColor(control).ShouldBe(Blue);
		control.Visibility.ShouldBe(Visibility.Collapsed);
		host.Tick(1, 0f, Surface);
		control.Opacity.ShouldBe(0.2f, Tolerance);
		host.Clock.HasActiveClocks.ShouldBeFalse();
	}

	/// <summary>Through the default transition, what the state left's setters set goes back to the property's own value: the
	/// opacity and the colour animate back, and the visibility, which nothing animates, is released as the transition
	/// starts.</summary>
	[Test]
	public void A_timed_transition_animates_what_the_state_lefts_setters_set_back_to_its_own_value()
	{
		var (host, control, group) = Rig();
		group.States.Add(State("Calm"));
		group.States.Add(Alert(control));
		group.Transitions.Add(Transition(null, null, 1));
		VisualStateManager.GoToState(control, "Alert", useTransitions: false).ShouldBeTrue();
		control.Opacity.ShouldBe(0.2f, Tolerance);

		VisualStateManager.GoToState(control, "Calm", useTransitions: true).ShouldBeTrue();
		control.Visibility.ShouldBe(Visibility.Visible);
		control.Opacity.ShouldBe(0.2f, Tolerance);
		BackgroundColor(control).ShouldBe(Blue);

		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.6f, Tolerance);
		BackgroundColor(control).ShouldBe(new HdrColor(0.5f, 0f, 0.5f, 1f));

		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(1f, Tolerance);
		BackgroundColor(control).ShouldBe(Red);
		host.Clock.HasActiveClocks.ShouldBeFalse();
	}

	[Test]
	public void A_change_no_transition_matches_happens_at_once()
	{
		var (_, control, group) = Rig();
		group.States.Add(State("Calm"));
		group.States.Add(Alert(control));
		group.Transitions.Add(Transition("Calm", "Alert", 1));
		VisualStateManager.GoToState(control, "Alert", useTransitions: false).ShouldBeTrue();

		VisualStateManager.GoToState(control, "Calm", useTransitions: true).ShouldBeTrue(); // the transition is for the other way

		control.Opacity.ShouldBe(1f);
		BackgroundColor(control).ShouldBe(Red);
		control.Visibility.ShouldBe(Visibility.Visible);
	}

	/// <summary>The generated storyboard goes to where the state entered's animation starts, its From, which then begins as
	/// the transition ends.</summary>
	[Test]
	public void A_timed_transition_animates_to_where_the_storyboard_of_the_state_entered_starts()
	{
		var (host, control, group) = Rig();
		group.States.Add(State("Calm"));
		group.States.Add(State("Pulse", Fade(control, to: 0.8, seconds: 1, from: 0.4)));
		group.Transitions.Add(Transition(null, "Pulse", 1));
		VisualStateManager.GoToState(control, "Calm", useTransitions: false).ShouldBeTrue();

		VisualStateManager.GoToState(control, "Pulse", useTransitions: true).ShouldBeTrue();
		control.Opacity.ShouldBe(1f, Tolerance);
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.7f, Tolerance);
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.4f, Tolerance); // Pulse's first frame
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.6f, Tolerance);
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.8f, Tolerance);
	}

	/// <summary>Where the state entered sets a property by a setter and animates it with no From, the generated animation
	/// goes to the setter's value, which the state's animation then starts from.</summary>
	[Test]
	public void A_timed_transition_animates_to_the_setter_an_animation_with_no_From_will_start_from()
	{
		var (host, control, group) = Rig();
		group.States.Add(State("Calm"));
		group.States.Add(State("Rising", Fade(control, to: 0.8, seconds: 1), OpacitySetter(control, 0.2f)));
		group.Transitions.Add(Transition(null, null, 1));
		VisualStateManager.GoToState(control, "Calm", useTransitions: false).ShouldBeTrue();

		VisualStateManager.GoToState(control, "Rising", useTransitions: true).ShouldBeTrue();
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.6f, Tolerance);
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.2f, Tolerance);
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.5f, Tolerance);
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.8f, Tolerance);
	}

	/// <summary>A property the transition's own storyboard animates is left to it, and the state entered waits for that
	/// storyboard too, though it runs past the generated duration.</summary>
	[Test]
	public void A_transitions_own_storyboard_animates_what_it_names_and_is_waited_for()
	{
		var (host, control, group) = Rig();
		group.States.Add(State("Calm"));
		group.States.Add(Alert(control));
		group.Transitions.Add(Transition(null, "Alert", 0.5, Fade(control, to: 0, seconds: 1)));
		VisualStateManager.GoToState(control, "Calm", useTransitions: false).ShouldBeTrue();

		VisualStateManager.GoToState(control, "Alert", useTransitions: true).ShouldBeTrue();
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.5f, Tolerance); // the transition's fade, not one generated to the setter's 0.2
		BackgroundColor(control).ShouldBe(Blue); // generated, and done in the half second it takes
		control.Visibility.ShouldBe(Visibility.Visible);

		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.2f, Tolerance);
		control.Visibility.ShouldBe(Visibility.Collapsed);
	}

	/// <summary>A transition that takes no time changes state at once, as with no transition, its storyboard begun first and
	/// held until the state is left.</summary>
	[Test]
	public void A_transition_that_takes_no_time_begins_its_storyboard_and_changes_at_once()
	{
		var (_, control, group) = Rig();
		group.States.Add(State("Calm"));
		group.States.Add(Alert(control));
		var mark = new Storyboard
		{
			Children = { new DoubleAnimation { To = 10, Duration = TimeSpan.Zero, Target = control, TargetProperty = FrameworkElement.HeightProperty } },
		};
		group.Transitions.Add(Transition(null, "Alert", 0, mark));
		VisualStateManager.GoToState(control, "Calm", useTransitions: false).ShouldBeTrue();

		VisualStateManager.GoToState(control, "Alert", useTransitions: true).ShouldBeTrue();

		control.Opacity.ShouldBe(0.2f, Tolerance);
		control.Visibility.ShouldBe(Visibility.Collapsed);
		control.Height.ShouldBe(10f);
		VisualStateManager.GoToState(control, "Calm", useTransitions: true).ShouldBeTrue();
		control.Height.ShouldBe(20f);
		control.Opacity.ShouldBe(1f);
	}

	/// <summary>
	/// Which transition a change takes, by WinUI's rule: one naming both states first, then one naming the state entered,
	/// then one naming the state left, the first listed among equals; names match ignoring case, one naming another state of
	/// the group rules a transition out, and one naming no state is no constraint; with none of those, the last default.
	/// Each transition here shows which it is by the opacity its storyboard holds.
	/// </summary>
	[Test]
	public void A_change_takes_the_transition_that_names_it_best()
	{
		var (_, control, group) = Rig();
		foreach (var name in new[] { "A", "B", "C", "D" })
			group.States.Add(State(name));
		group.Transitions.Add(Marked(null, "B", 0.2));
		group.Transitions.Add(Marked("A", null, 0.3));
		group.Transitions.Add(Marked(null, null, 0.5));
		group.Transitions.Add(Marked("a", "b", 0.4));
		group.Transitions.Add(Marked(null, "B", 0.8));
		group.Transitions.Add(Marked("Nowhere", "C", 0.7));
		group.Transitions.Add(Marked(null, null, 0.6));

		Through("A", "B").ShouldBe(0.4f, Tolerance); // both named, ignoring case
		Through("C", "B").ShouldBe(0.2f, Tolerance); // the state entered named; the first of two
		Through("A", "C").ShouldBe(0.7f, Tolerance); // the state entered beats the state left; Nowhere is no constraint
		Through("A", "D").ShouldBe(0.3f, Tolerance); // the state left named
		Through("B", "A").ShouldBe(0.6f, Tolerance); // none: the last default

		VisualTransition Marked(string? from, string? to, double opacity) => Transition(from, to, 0, new Storyboard
		{
			Children =
			{
				new DoubleAnimation { From = opacity, To = opacity, Duration = TimeSpan.FromSeconds(1), Target = control, TargetProperty = UIElement.OpacityProperty },
			},
		});

		float Through(string from, string to)
		{
			VisualStateManager.GoToState(control, from, useTransitions: false).ShouldBeTrue();
			control.Opacity.ShouldBe(1f);
			VisualStateManager.GoToState(control, to, useTransitions: true).ShouldBeTrue();
			return control.Opacity;
		}
	}

	/// <summary>Another change cuts a timed transition short and goes on from what it shows: the state it was going to never
	/// applies its setters.</summary>
	[Test]
	public void A_change_mid_transition_goes_on_from_what_it_shows()
	{
		var (host, control, group) = Rig();
		group.States.Add(State("Calm"));
		group.States.Add(Alert(control));
		group.Transitions.Add(Transition(null, null, 1));
		VisualStateManager.GoToState(control, "Calm", useTransitions: false).ShouldBeTrue();
		VisualStateManager.GoToState(control, "Alert", useTransitions: true).ShouldBeTrue();
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.6f, Tolerance);

		VisualStateManager.GoToState(control, "Calm", useTransitions: true).ShouldBeTrue();
		control.Opacity.ShouldBe(0.6f, Tolerance);
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(0.8f, Tolerance);
		control.Visibility.ShouldBe(Visibility.Visible);
		host.Tick(0.5, 0f, Surface);
		control.Opacity.ShouldBe(1f, Tolerance);
		BackgroundColor(control).ShouldBe(Red);
		control.Visibility.ShouldBe(Visibility.Visible);
		host.Clock.HasActiveClocks.ShouldBeFalse();
	}

	/// <summary>Going to the state a timed transition is going to carries on with it, as WinUI does; without transitions,
	/// it finishes at once, so the state is shown as it would be with no transition.</summary>
	[Test]
	public void Going_to_the_state_a_transition_is_going_to_carries_on_or_without_transitions_finishes_it()
	{
		var (host, control, group) = Rig();
		group.States.Add(State("Calm"));
		group.States.Add(Alert(control));
		group.Transitions.Add(Transition(null, null, 1));
		VisualStateManager.GoToState(control, "Calm", useTransitions: false).ShouldBeTrue();
		VisualStateManager.GoToState(control, "Alert", useTransitions: true).ShouldBeTrue();
		host.Tick(0.5, 0f, Surface);

		VisualStateManager.GoToState(control, "Alert", useTransitions: true).ShouldBeTrue();
		control.Opacity.ShouldBe(0.6f, Tolerance);
		control.Visibility.ShouldBe(Visibility.Visible);

		VisualStateManager.GoToState(control, "Alert", useTransitions: false).ShouldBeTrue();
		control.Opacity.ShouldBe(0.2f, Tolerance);
		BackgroundColor(control).ShouldBe(Blue);
		control.Visibility.ShouldBe(Visibility.Collapsed);
		host.Tick(1, 0f, Surface);
		control.Opacity.ShouldBe(0.2f, Tolerance);
		host.Clock.HasActiveClocks.ShouldBeFalse();
	}

	[Test]
	public void With_no_clock_a_timed_transition_changes_at_once()
	{
		var (_, control, group) = Rig(attach: false);
		group.States.Add(State("Calm"));
		group.States.Add(Alert(control));
		group.Transitions.Add(Transition(null, null, 1));

		VisualStateManager.GoToState(control, "Alert", useTransitions: true).ShouldBeTrue();
		control.Opacity.ShouldBe(0.2f, Tolerance);
		control.Visibility.ShouldBe(Visibility.Collapsed);
		VisualStateManager.GoToState(control, "Calm", useTransitions: true).ShouldBeTrue();
		control.Opacity.ShouldBe(1f);
		control.Visibility.ShouldBe(Visibility.Visible);
	}

	[Test]
	public void Changing_state_with_setters_allocates_nothing_once_warm()
	{
		var (host, control, group) = Rig();
		group.States.Add(State("Calm"));
		group.States.Add(Alert(control));
		group.States.Add(State("Rising", Fade(control, to: 0.8, seconds: 0.1), OpacitySetter(control, 0.2f)));
		Cycle(); // the setters' bindings, the clock's entries and the group's lists are made here and reused after

		Allocations.ShouldAllocateNothing(() =>
		{
			for (var i = 0; i < 4; i++)
				Cycle();
		});
		control.Opacity.ShouldBe(1f);

		void Cycle()
		{
			VisualStateManager.GoToState(control, "Alert", useTransitions: true);
			Frames(2);
			VisualStateManager.GoToState(control, "Rising", useTransitions: true);
			Frames(10);
			VisualStateManager.GoToState(control, "Alert", useTransitions: false);
			Frames(2);
			VisualStateManager.GoToState(control, "Calm", useTransitions: false);
			Frames(2);
		}

		void Frames(int count)
		{
			for (var i = 0; i < count; i++)
			{
				host.Tick(1.0 / 60.0, 0f, Surface);
				host.Render();
			}
		}
	}

	// --- XAML ---

	/// <summary>Sample/TransitionsView.xaml: Off to On over a second, eased in, holding On's setters back until it has run;
	/// back through the default transition, half a second, whose own storyboard widens the lamp.</summary>
	[Test]
	public void Transitions_written_in_XAML_run_as_WinUIs_do()
	{
		var view = new Sample.TransitionsView();
		view.InitializeComponent();
		var host = new UIHost();
		host.CreateRoot(UILayer.Default).Root.Content = view.Root;
		host.Tick(0, 0f, Surface);
		VisualStateManager.GoToState(view.Switch, "Off", useTransitions: false).ShouldBeTrue();

		VisualStateManager.GoToState(view.Switch, "On", useTransitions: true).ShouldBeTrue();
		view.Lamp.Opacity.ShouldBe(0.2f, Tolerance);
		host.Tick(0.5, 0f, Surface);
		view.Lamp.Opacity.ShouldBe(0.4f, Tolerance); // a quarter of the way, eased in
		view.Label.Visibility.ShouldBe(Visibility.Collapsed);
		host.Tick(0.5, 0f, Surface);
		view.Lamp.Opacity.ShouldBe(1f, Tolerance);
		((SolidColorBrush)view.Lamp.Background!).Color.ShouldBe(Red);
		view.Label.Visibility.ShouldBe(Visibility.Visible);

		VisualStateManager.GoToState(view.Switch, "Off", useTransitions: true).ShouldBeTrue();
		view.Label.Visibility.ShouldBe(Visibility.Collapsed); // nothing animates it back: released as the transition starts
		host.Tick(0.25, 0f, Surface);
		view.Lamp.Opacity.ShouldBe(0.6f, Tolerance);
		view.Lamp.Width.ShouldBe(15f, Tolerance);
		host.Tick(0.25, 0f, Surface);
		view.Lamp.Opacity.ShouldBe(0.2f, Tolerance);
		view.Lamp.Width.ShouldBe(10f); // the transition's storyboard stops with it
		((SolidColorBrush)view.Lamp.Background!).Color.ShouldBe(new HdrColor(0f, 0f, 0f, 1f));
	}

	// --- Generator ---

	private const string CodeBehind = "namespace Demo { public partial class V { } }";

	// A view with a Border "Box", whose group "G" holds `transitions` in its <VisualStateGroup.Transitions>, then the states
	// A and S, S setting Box's opacity.
	private static string View(string transitions) => $$"""
		<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
		            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
		            x:Class="Demo.V">
		  <Border x:Name="Box" Width="10" Height="10" />
		  <ContentControl>
		    <VisualStateManager.VisualStateGroups>
		      <VisualStateGroup x:Name="G">
		        <VisualStateGroup.Transitions>{{transitions}}</VisualStateGroup.Transitions>
		        <VisualState x:Name="A" />
		        <VisualState x:Name="S">
		          <VisualState.Setters><Setter Target="Box.Opacity" Value="0.5" /></VisualState.Setters>
		        </VisualState>
		      </VisualStateGroup>
		    </VisualStateManager.VisualStateGroups>
		  </ContentControl>
		</StackPanel>
		""";

	[Test]
	public void Transitions_become_VisualTransitions_of_their_group()
	{
		var xaml = View("""
			<VisualTransition From="A" To="s" GeneratedDuration="0:0:0.25">
			  <VisualTransition.GeneratedEasingFunction><CubicEase EasingMode="EaseOut" /></VisualTransition.GeneratedEasingFunction>
			  <Storyboard>
			    <DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Width" To="20" Duration="0:0:0.25" />
			  </Storyboard>
			</VisualTransition>
			<VisualTransition To="A" From="">
			  <VisualTransition.Storyboard><Storyboard /></VisualTransition.Storyboard>
			</VisualTransition>
			""");
		var result = XamlGeneratorHarness.Run(xaml, CodeBehind);
		var code = result.AllGeneratedText();

		result.DiagnosticIds().ShouldBeEmpty();
		code.Split("new global::BinaryVibrance.Vysara.Animation.VisualTransition()").Length.ShouldBe(3);
		code.ShouldContain(".From = \"A\";");
		code.ShouldContain(".To = \"s\";"); // as written: WinUI matches it ignoring case
		code.ShouldContain(".To = \"A\";");
		code.ShouldNotContain(".From = \"\";"); // an empty name names no state, as none
		code.ShouldContain(".GeneratedDuration = ");
		code.ShouldContain(".GeneratedEasingFunction = new global::BinaryVibrance.Vysara.Animation.CubicEase");
		code.ShouldContain(".Storyboard = __sb");
		code.ShouldContain(".Transitions.Add(");
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind).ShouldBeEmpty();
	}

	[Test]
	[Arguments("""<VisualTransition From="Nowhere" />""", "VYSARA031")]                       // names no state of the group
	[Arguments("""<VisualTransition From="A" To="T" />""", "VYSARA031")]
	[Arguments("""<VisualTransition Bogus="1" />""", "VYSARA004")]
	[Arguments("""<VisualTransition GeneratedDuration="soon" />""", "VYSARA012")]
	[Arguments("""<VisualTransition><Border /></VisualTransition>""", "VYSARA025")]            // holds a Storyboard
	[Arguments("""<VisualTransition><Storyboard /><Storyboard /></VisualTransition>""", "VYSARA025")]
	[Arguments("""<Storyboard />""", "VYSARA020")]                                             // not a transition
	[Arguments("""text""", "VYSARA020")]
	public void A_bad_transition_diagnoses(string transitions, string id) =>
		XamlGeneratorHarness.Run(View(transitions), CodeBehind).DiagnosticIds().ShouldBe([id]);

	[Test]
	public void A_transition_naming_no_state_says_which_group()
	{
		var diagnostic = XamlGeneratorHarness.Run(View("""<VisualTransition To="Nowhere" />"""), CodeBehind).Diagnostics.ShouldHaveSingleItem();
		diagnostic.GetMessage().ShouldBe("VisualTransition To=\"Nowhere\" names no VisualState of the group 'G'");
	}

	[Test]
	public void A_second_Transitions_of_one_group_is_reported()
	{
		var xaml = View("").Replace("<VisualState x:Name=\"A\" />", "<VisualStateGroup.Transitions /><VisualState x:Name=\"A\" />", StringComparison.Ordinal);
		XamlGeneratorHarness.Run(xaml, CodeBehind).DiagnosticIds().ShouldBe(["VYSARA025"]);
	}
}
