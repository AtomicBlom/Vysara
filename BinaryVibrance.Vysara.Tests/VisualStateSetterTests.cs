using System.Numerics;
using BinaryVibrance.Vysara.Animation;
using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Media;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// WinUI's <c>&lt;VisualState.Setters&gt;</c>: <c>&lt;Setter Target="Name.Property" Value="…" /&gt;</c>, an attached property
/// written <c>Name.(Grid.Column)</c>, values converted as an object keyframe's are, <c>{StaticResource}</c> and
/// <c>&lt;Setter.Value&gt;</c> included. The generator makes each a <see cref="VisualStateSetter"/> of its state, which holds
/// its value while the state is current, over a local value as an animation does, and releases it when the state is left,
/// with transitions or without and with no clock. WinUI applies a state's setters and then begins its storyboard, so where
/// an animation of the state sets a property a setter does too, the animation wins, as it does here. Two setters of one
/// state setting one property are reported. <see cref="VisualTransitionTests"/> covers the rules setters follow at run time.
/// </summary>
public sealed class VisualStateSetterTests
{
	private static readonly Vector2 Surface = new(200f, 100f);

	private static (Sample.StateSettersView View, UIHost Host) Hosted()
	{
		var view = new Sample.StateSettersView();
		view.InitializeComponent();
		var host = new UIHost();
		host.CreateRoot(UILayer.Default).Root.Content = view.Root;
		host.Tick(0, 0f, Surface);
		return (view, host);
	}

	[Test]
	[Arguments(true)]
	[Arguments(false)]
	public void A_states_setters_hold_while_it_is_current_and_are_released_when_it_is_left(bool useTransitions)
	{
		var (view, host) = Hosted();
		var ownBackground = view.Panel.Background;

		VisualStateManager.GoToState(view.Switch, "Marked", useTransitions).ShouldBeTrue();
		host.Tick(0, 0f, Surface);
		view.Panel.Background.ShouldBeSameAs(view.Switch.FindResource("Mark"));
		Grid.GetColumn(view.Panel).ShouldBe(1);
		view.Caption.Text.ShouldBe("Marked");

		VisualStateManager.GoToState(view.Switch, "Unmarked", useTransitions).ShouldBeTrue();
		host.Tick(0, 0f, Surface);
		view.Panel.Background.ShouldBeSameAs(ownBackground);
		Grid.GetColumn(view.Panel).ShouldBe(0);
		view.Caption.Text.ShouldBe("Plain");
	}

	[Test]
	public void A_setter_holds_over_a_local_value_which_shows_once_the_state_is_left()
	{
		var (view, host) = Hosted();

		VisualStateManager.GoToState(view.Switch, "Marked", useTransitions: false).ShouldBeTrue();
		view.Caption.Text = "Local";
		host.Tick(0, 0f, Surface);
		view.Caption.Text.ShouldBe("Marked");

		VisualStateManager.GoToState(view.Switch, "Unmarked", useTransitions: false).ShouldBeTrue();
		view.Caption.Text.ShouldBe("Local");
	}

	[Test]
	public void A_detached_views_setters_apply_at_once_and_are_released_on_leaving()
	{
		var view = new Sample.StateSettersView();
		view.InitializeComponent(); // never attached: no clock

		VisualStateManager.GoToState(view.Switch, "Marked", useTransitions: true).ShouldBeTrue();
		Grid.GetColumn(view.Panel).ShouldBe(1);
		view.Caption.Text.ShouldBe("Marked");
		VisualStateManager.GoToState(view.Switch, "Unmarked", useTransitions: true).ShouldBeTrue();
		Grid.GetColumn(view.Panel).ShouldBe(0);
		view.Caption.Text.ShouldBe("Plain");
	}

	[Test]
	public void Setters_and_a_storyboard_of_one_state_run_together()
	{
		var (view, host) = Hosted();

		VisualStateManager.GoToState(view.Switch, "Hidden", useTransitions: true).ShouldBeTrue();
		host.Tick(0, 0f, Surface);
		view.Panel.Visibility.ShouldBe(Visibility.Collapsed);
		host.Tick(0.25, 0f, Surface);
		view.Caption.Opacity.ShouldBe(0.5f, 1e-6f);
		view.Panel.Visibility.ShouldBe(Visibility.Collapsed);

		VisualStateManager.GoToState(view.Switch, "Shown", useTransitions: true).ShouldBeTrue();
		host.Tick(0, 0f, Surface);
		view.Panel.Visibility.ShouldBe(Visibility.Visible);
		view.Caption.Opacity.ShouldBe(1f);
	}

	// Dim's setter makes the board 0.2 and its storyboard animates it from 0.4 to 0.8: as in WinUI, where the setters apply
	// and then the storyboard begins, the animation shows throughout, and holds its end once done.
	[Test]
	public void An_animation_of_a_property_a_setter_of_its_state_sets_wins()
	{
		var (view, host) = Hosted();

		VisualStateManager.GoToState(view.Switch, "Dim", useTransitions: true).ShouldBeTrue();
		host.Tick(0, 0f, Surface);
		view.Board.Opacity.ShouldBe(0.4f, 1e-6f);
		host.Tick(0.25, 0f, Surface);
		view.Board.Opacity.ShouldBe(0.6f, 1e-6f);
		host.Tick(0.5, 0f, Surface);
		view.Board.Opacity.ShouldBe(0.8f, 1e-6f);
		host.Tick(1, 0f, Surface);
		view.Board.Opacity.ShouldBe(0.8f, 1e-6f);

		VisualStateManager.GoToState(view.Switch, "Bright", useTransitions: true).ShouldBeTrue();
		host.Tick(0, 0f, Surface);
		view.Board.Opacity.ShouldBe(1f);
	}

	[Test]
	public void Without_transitions_or_a_clock_the_animation_of_a_property_a_setter_sets_shows_its_end()
	{
		var (view, host) = Hosted();
		VisualStateManager.GoToState(view.Switch, "Dim", useTransitions: false).ShouldBeTrue();
		host.Tick(0, 0f, Surface);
		view.Board.Opacity.ShouldBe(0.8f, 1e-6f);
		VisualStateManager.GoToState(view.Switch, "Bright", useTransitions: false).ShouldBeTrue();
		host.Tick(0, 0f, Surface);
		view.Board.Opacity.ShouldBe(1f);

		var detached = new Sample.StateSettersView();
		detached.InitializeComponent(); // never attached: no clock
		VisualStateManager.GoToState(detached.Switch, "Dim", useTransitions: true).ShouldBeTrue();
		detached.Board.Opacity.ShouldBe(0.8f, 1e-6f);
		VisualStateManager.GoToState(detached.Switch, "Bright", useTransitions: true).ShouldBeTrue();
		detached.Board.Opacity.ShouldBe(1f);
	}

	// --- Generator ---

	private const string CodeBehind = "namespace Demo { public partial class V { } }";

	// A view with a Border "Box" in a Grid and a TextBlock "Label", and one visual state holding `content`: its setters and
	// storyboard.
	private static string View(string content) => $$"""
		<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
		            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
		            x:Class="Demo.V">
		  <Grid>
		    <Border x:Name="Box" Width="10" Height="10" Background="#FF0000" />
		  </Grid>
		  <TextBlock x:Name="Label" Text="Hi" />
		  <ContentControl x:Name="Host">
		    <ContentControl.Resources>
		      <SolidColorBrush x:Key="Accent" Color="#00FF00" />
		    </ContentControl.Resources>
		    <VisualStateManager.VisualStateGroups>
		      <VisualStateGroup x:Name="G">
		        <VisualState x:Name="A" />
		        <VisualState x:Name="S">
		          {{content}}
		        </VisualState>
		      </VisualStateGroup>
		    </VisualStateManager.VisualStateGroups>
		  </ContentControl>
		</StackPanel>
		""";

	private static string Setters(string setters) => $"<VisualState.Setters>{setters}</VisualState.Setters>";

	[Test]
	public void A_setter_becomes_a_VisualStateSetter_of_its_state()
	{
		var xaml = View(Setters("""
			<Setter Target="Box.Visibility" Value="Collapsed" />
			<Setter Target="Box.(Grid.Row)" Value="2" />
			<Setter Target="Box.Background" Value="{StaticResource Accent}" />
			<Setter Target="Label.Text"><Setter.Value>Bye</Setter.Value></Setter>
			<Setter Target="Label.(UIElement.Opacity)" Value="0.5" />
			"""));
		var result = XamlGeneratorHarness.Run(xaml, CodeBehind);
		var code = result.AllGeneratedText();

		result.DiagnosticIds().ShouldBeEmpty();
		code.ShouldContain("new global::BinaryVibrance.Vysara.Animation.VisualState { Name = \"A\", Storyboard = null }");
		code.ShouldContain("new global::BinaryVibrance.Vysara.Animation.VisualState { Name = \"S\", Storyboard = null }");
		code.Split("new global::BinaryVibrance.Vysara.Animation.VisualStateSetter()").Length.ShouldBe(6);
		code.Split(".Setters.Add(").Length.ShouldBe(6);
		code.ShouldNotContain("ObjectAnimationUsingKeyFrames");
		code.ShouldContain(".Target = Box;");
		code.ShouldContain(".TargetProperty = new global::BinaryVibrance.Vysara.Animation.PropertyPath(global::BinaryVibrance.Vysara.UIElement.VisibilityProperty);");
		code.ShouldContain(".TargetProperty = new global::BinaryVibrance.Vysara.Animation.PropertyPath(global::BinaryVibrance.Vysara.Controls.Grid.RowProperty);");
		code.ShouldContain(".Value = global::BinaryVibrance.Vysara.Visibility.Collapsed;");
		code.ShouldContain(".Value = 2;");
		code.ShouldContain(".Value = (Host.FindResource(\"Accent\")) as global::BinaryVibrance.Vysara.Media.Brush;");
		code.ShouldContain(".Value = \"Bye\";");
		code.ShouldContain(".Value = 0.5f;");
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind).ShouldBeEmpty();
	}

	[Test]
	public void A_states_setters_and_its_storyboard_are_emitted_apart()
	{
		var xaml = View(Setters("""<Setter Target="Box.Visibility" Value="Collapsed" />""") + """
			<Storyboard>
			  <DoubleAnimation Storyboard.TargetName="Label" Storyboard.TargetProperty="Opacity" To="0" Duration="0:0:1" />
			</Storyboard>
			""");
		var result = XamlGeneratorHarness.Run(xaml, CodeBehind);
		var code = result.AllGeneratedText();

		result.DiagnosticIds().ShouldBeEmpty();
		// The storyboard holds its own animation alone; the setter is the state's.
		code.Split("new global::BinaryVibrance.Vysara.Animation.Storyboard()").Length.ShouldBe(2);
		code.ShouldContain("new global::BinaryVibrance.Vysara.Animation.VisualState { Name = \"S\", Storyboard = __sb");
		code.ShouldContain(".Setters.Add(");
		code.ShouldNotContain("ObjectAnimationUsingKeyFrames");
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind).ShouldBeEmpty();
	}

	[Test]
	public void A_setter_in_a_ControlTemplate_targets_its_part()
	{
		var xaml = """
			<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
			            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
			            x:Class="Demo.V">
			  <ContentControl>
			    <ContentControl.Template>
			      <ControlTemplate TargetType="ContentControl">
			        <Border x:Name="Chrome">
			          <VisualStateManager.VisualStateGroups>
			            <VisualStateGroup x:Name="CommonStates">
			              <VisualState x:Name="Normal" />
			              <VisualState x:Name="PointerOver">
			                <VisualState.Setters>
			                  <Setter Target="Chrome.Background" Value="Teal" />
			                </VisualState.Setters>
			              </VisualState>
			            </VisualStateGroup>
			          </VisualStateManager.VisualStateGroups>
			          <ContentPresenter Content="{TemplateBinding Content}" />
			        </Border>
			      </ControlTemplate>
			    </ContentControl.Template>
			  </ContentControl>
			</StackPanel>
			""";

		XamlGeneratorHarness.Run(xaml, CodeBehind).DiagnosticIds().ShouldBeEmpty();
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind).ShouldBeEmpty();
	}

	[Test]
	[Arguments("""<Setter Target="Nobody.Opacity" Value="0" />""", "VYSARA021")]                 // names no element
	[Arguments("""<Setter Target="Opacity" Value="0" />""", "VYSARA021")]                        // no element at all
	[Arguments("""<Setter Target="(Grid.Row)" Value="1" />""", "VYSARA021")]
	[Arguments("""<Setter Target="Box." Value="1" />""", "VYSARA021")]
	[Arguments("""<Setter Target="Box.Nope" Value="0" />""", "VYSARA021")]                       // no such property
	[Arguments("""<Setter Target="Box.(Grid.Nope)" Value="0" />""", "VYSARA021")]
	[Arguments("""<Setter Target="Box.(UIElement.Visibility).(UIElement.Opacity)" Value="0" />""", "VYSARA021")]
	[Arguments("""<Setter Target="Box.Visibility" Value="Sideways" />""", "VYSARA012")]           // not a member of Visibility
	[Arguments("""<Setter Target="Box.(Grid.Row)" Value="lots" />""", "VYSARA012")]
	[Arguments("""<Setter Target="Box.Visibility" Value="{x:Bind Nope}" />""", "VYSARA007")]      // markup outside the subset
	[Arguments("""<Setter Target="Box.Visibility" />""", "VYSARA020")]                           // no value
	[Arguments("""<Setter Value="Collapsed" />""", "VYSARA020")]                                 // no target
	[Arguments("""<Setter Target="Box.Visibility" Value="Visible"><Setter.Value>Collapsed</Setter.Value></Setter>""", "VYSARA020")] // two values
	[Arguments("""<Setter Target="Box.Background"><Setter.Value><TranslateTransform /></Setter.Value></Setter>""", "VYSARA020")] // not a brush
	[Arguments("""<Setter Target="Box.Background"><SolidColorBrush Color="Red" /></Setter>""", "VYSARA020")] // no <Setter.Value> round it
	[Arguments("""<Setter Property="Opacity" Value="0" />""", "VYSARA025")]                      // a style's form
	[Arguments("""<Setter Target="Box.Visibility" Value="Collapsed" Bogus="1" />""", "VYSARA004")]
	[Arguments("""<DiscreteObjectKeyFrame KeyTime="0" Value="1" />""", "VYSARA020")]              // not a setter
	[Arguments("""<Setter Target="Box.Opacity" Value="0" /><Setter Target="Box.(UIElement.Opacity)" Value="1" />""", "VYSARA025")] // set twice
	public void A_bad_setter_diagnoses(string setters, string id) =>
		XamlGeneratorHarness.Run(View(Setters(setters)), CodeBehind).DiagnosticIds().ShouldBe([id]);

	// Which wins is settled as the state is entered, setters first, as WinUI's; the generator reports nothing.
	[Test]
	public void A_setter_and_an_animation_of_one_property_compile()
	{
		var xaml = View(Setters("""<Setter Target="Box.Opacity" Value="0" />""") + """
			<Storyboard>
			  <DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="(UIElement.Opacity)" To="1" Duration="0:0:1" />
			</Storyboard>
			""");
		var result = XamlGeneratorHarness.Run(xaml, CodeBehind);
		var code = result.AllGeneratedText();

		result.DiagnosticIds().ShouldBeEmpty();
		code.ShouldContain("new global::BinaryVibrance.Vysara.Animation.VisualStateSetter()");
		code.ShouldContain("new global::BinaryVibrance.Vysara.Animation.DoubleAnimation()");
		XamlGeneratorHarness.CompileErrors(xaml, CodeBehind).ShouldBeEmpty();
	}

	[Test]
	public void A_bad_setter_value_names_the_target_and_its_type()
	{
		var diagnostic = XamlGeneratorHarness.Run(View(Setters("""<Setter Target="Box.Visibility" Value="Sideways" />""")), CodeBehind)
			.Diagnostics.ShouldHaveSingleItem();
		diagnostic.GetMessage().ShouldBe("'Sideways' is not a valid value for property 'Box.Visibility' of type 'BinaryVibrance.Vysara.Visibility': expected a member of Visibility");
	}

	[Test]
	public void A_target_naming_no_element_says_so()
	{
		var diagnostic = XamlGeneratorHarness.Run(View(Setters("""<Setter Target="Nobody.Opacity" Value="0" />""")), CodeBehind)
			.Diagnostics.ShouldHaveSingleItem();
		diagnostic.GetMessage().ShouldBe("Property path 'Nobody.Opacity' does not resolve: 'Nobody' names no x:Name'd element in this view");
	}

	// Properties, ordinary and attached, of the view's own class and of a control derived from ContentControl, and an attached
	// one that takes one kind of brush.
	private const string OwnersCodeBehind = """
		namespace Demo
		{
			using BinaryVibrance.Vysara;
			using BinaryVibrance.Vysara.Controls;
			using BinaryVibrance.Vysara.Media;
			public partial class V
			{
				public static readonly DependencyProperty<V, float> DepthProperty = DependencyProperty.RegisterAttached<V, float>("Depth", new PropertyMetadata<V, float>());
				public static void SetDepth(V view, float value) => view.SetValue(DepthProperty, value);
				public static readonly DependencyProperty<V, float> ReachProperty = DependencyProperty.Register<V, float>("Reach", new PropertyMetadata<V, float>());
				public static readonly DependencyProperty<V, Brush> FillProperty = DependencyProperty.Register<V, Brush>("Fill", new PropertyMetadata<V, Brush>());
			}
			public sealed class Badge : ContentControl
			{
				public static readonly DependencyProperty<Badge, float> LevelProperty = DependencyProperty.RegisterAttached<Badge, float>("Level", new PropertyMetadata<Badge, float>());
				public static void SetLevel(Badge badge, float value) => badge.SetValue(LevelProperty, value);
				public static readonly DependencyProperty<Badge, float> CountProperty = DependencyProperty.Register<Badge, float>("Count", new PropertyMetadata<Badge, float>());
			}
			public sealed class Tint : DependencyObject
			{
				public static readonly DependencyProperty<SolidColorBrush, float> AmountProperty = DependencyProperty.RegisterAttached<SolidColorBrush, float>("Amount", new PropertyMetadata<SolidColorBrush, float>());
				public static void SetAmount(SolidColorBrush brush, float value) => brush.SetValue(AmountProperty, value);
			}
		}
		""";

	// The view's half that leaves its base class to the markup, and the half that names it.
	private static readonly string[] CodeBehinds =
		[OwnersCodeBehind, OwnersCodeBehind.Replace("partial class V", "partial class V : ContentControl")];

	// A view that is a ContentControl named "Me", holding a Border "Box", with one visual state holding `content`.
	private static string NamedView(string content) => $$"""
		<ContentControl xmlns="https://github.com/AtomicBlom/Vysara/ui"
		                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
		                xmlns:local="using:Demo"
		                x:Class="Demo.V" x:Name="Me">
		  <VisualStateManager.VisualStateGroups>
		    <VisualStateGroup x:Name="G">
		      <VisualState x:Name="S">
		        {{content}}
		      </VisualState>
		    </VisualStateGroup>
		  </VisualStateManager.VisualStateGroups>
		  <StackPanel><Border x:Name="Box" /><ContentControl x:Name="Plain" /><local:Badge x:Name="Mark" /></StackPanel>
		</ContentControl>
		""";

	private static string Animated(string element, string path) =>
		$"""<Storyboard><DoubleAnimation Storyboard.TargetName="{element}" Storyboard.TargetProperty="{path}" To="1" /></Storyboard>""";

	/// <summary>An element is of the type it is written as, so a property of a type derived from that one, or an attached
	/// property that takes only such a type, can't be set on it, by a setter or by an animation. The view itself is of its own
	/// class.</summary>
	[Test]
	[Arguments("Plain", "(local:Badge.Level)", "'Badge.Level' is set on a Badge, not a ContentControl")]
	[Arguments("Plain", "(local:V.Depth)", "'V.Depth' is set on a V, not a ContentControl")]
	[Arguments("Me", "(local:Badge.Level)", "'Badge.Level' is set on a Badge, not a ContentControl")]
	[Arguments("Plain", "(local:Badge.Count)", "'Badge.Count' does not apply to a ContentControl")]
	[Arguments("Plain", "(local:V.Reach)", "'V.Reach' does not apply to a ContentControl")]
	[Arguments("Me", "(local:Badge.Count)", "'Badge.Count' does not apply to a ContentControl")]
	[Arguments("Plain", "Reach", "'ContentControl' has no dependency property 'Reach'")]
	public void A_property_of_a_type_derived_from_the_elements_is_VYSARA021_at_its_line(string element, string path, string why)
	{
		foreach (var codeBehind in CodeBehinds)
		{
			foreach (var content in new[] { Setters($"""<Setter Target="{element}.{path}" Value="1" />"""), Animated(element, path) })
			{
				var diagnostic = XamlGeneratorHarness.Run(NamedView(content), codeBehind).Diagnostics.ShouldHaveSingleItem();
				diagnostic.Id.ShouldBe("VYSARA021");
				diagnostic.GetMessage().ShouldEndWith(why);
				diagnostic.Location.GetLineSpan().StartLinePosition.Line.ShouldBe(7);
			}
		}
	}

	/// <summary>The view's class, which its markup derives from the root's type, takes its own properties and the attached
	/// ones that take it, named alone or through the class, and an object a property holds may be of a more derived type than
	/// the property's.</summary>
	[Test]
	[Arguments("Me", "(local:V.Depth)")]
	[Arguments("Mark", "(local:Badge.Level)")]
	[Arguments("Box", "(Border.Background).(local:Tint.Amount)")]
	[Arguments("Me", "(local:V.Reach)")]
	[Arguments("Me", "Reach")]
	[Arguments("Me", "Fill.(local:Tint.Amount)")]
	[Arguments("Me", "Opacity")]
	[Arguments("Me", "(UIElement.Opacity)")]
	[Arguments("Mark", "(local:Badge.Count)")]
	[Arguments("Box", "(UIElement.RenderTransform).(TranslateTransform.X)")]
	public void A_property_its_object_may_take_resolves(string element, string path)
	{
		foreach (var codeBehind in CodeBehinds)
		{
			foreach (var content in new[] { Setters($"""<Setter Target="{element}.{path}" Value="1" />"""), Animated(element, path) })
			{
				var xaml = NamedView(content);
				XamlGeneratorHarness.Run(xaml, codeBehind).Diagnostics.ShouldBeEmpty();
				XamlGeneratorHarness.CompileErrors(xaml, codeBehind).ShouldBeEmpty();
			}
		}
	}

	/// <summary>A colour animation aimed at a brush property of the view is told a path that works: through the root's type for
	/// a property that type has, and as the markup names it for one that only the view's own class has.</summary>
	[Test]
	[Arguments("Background", "'(ContentControl.Background).(SolidColorBrush.Color)'")]
	[Arguments("Fill", "'Fill.(SolidColorBrush.Color)'")]
	public void The_path_suggested_for_a_brush_of_the_view_resolves(string property, string suggested)
	{
		static string Coloured(string path) => NamedView($"""<Storyboard><ColorAnimation Storyboard.TargetName="Me" Storyboard.TargetProperty="{path}" To="Red" /></Storyboard>""");
		foreach (var codeBehind in CodeBehinds)
		{
			var diagnostic = XamlGeneratorHarness.Run(Coloured(property), codeBehind).Diagnostics.ShouldHaveSingleItem();
			diagnostic.Id.ShouldBe("VYSARA023");
			diagnostic.GetMessage().ShouldContain(suggested);
			XamlGeneratorHarness.Run(Coloured(suggested.Trim('\'')), codeBehind).Diagnostics.ShouldBeEmpty();
		}
	}
}
