using Microsoft.CodeAnalysis;

namespace BinaryVibrance.Vysara.Tests;

/// <summary>
/// The published XAML subset, the contract in Planning.md, as a test. Every form it lists as <b>In</b> appears here as
/// markup that must generate with no diagnostic at all and compile. Every form it lists as <b>planned</b>, and every WinUI
/// form it lists as <b>Out</b>, must be reported as an error, so no form can pass by being silently dropped. A form that
/// builds with exactly one warning is one that is ignored because ignoring it changes nothing the view shows (<c>x:Uid</c>, and an
/// <c>x:Name</c> or <c>x:Key</c> that names nothing), or one that is a mistake unless the application's C# makes it right. A
/// form added to the contract belongs in one of the four tables.
/// </summary>
public sealed class XamlSubsetContractTests
{
	private const string CodeBehind = """
		namespace Demo
		{
			public partial class V
			{
				public Vm ViewModel { get; } = new();
				public void OnClick(object sender, BinaryVibrance.Vysara.RoutedEvents.RoutedEventArgs e) { }
			}
			public sealed class Vm : System.ComponentModel.INotifyPropertyChanged
			{
				public string? Caption { get; set; }
				public Inner Child { get; } = new();
				public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
			}
			public sealed class Inner : System.ComponentModel.INotifyPropertyChanged
			{
				public string Name { get; set; } = "";
				public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
			}
			public sealed class Item { public string Title { get; set; } = ""; }
			public sealed class Plate : BinaryVibrance.Vysara.Controls.ContentControl
			{
				public float Locked { get; private set; }
				public float Depth { get; init; }
				public static readonly BinaryVibrance.Vysara.DependencyProperty<Plate, float> TiltProperty =
					BinaryVibrance.Vysara.DependencyProperty.RegisterAttached<Plate, float>("Tilt", new BinaryVibrance.Vysara.PropertyMetadata<Plate, float>());
				public static void SetTilt(Plate plate, float value) => plate.SetValue(TiltProperty, value);
				public static readonly BinaryVibrance.Vysara.DependencyProperty<Plate, float> LeanProperty =
					BinaryVibrance.Vysara.DependencyProperty.Register<Plate, float>("Lean", new BinaryVibrance.Vysara.PropertyMetadata<Plate, float>());
				private static void SetKept(BinaryVibrance.Vysara.UIElement element, float value) { }
			}
			public struct Pair { public float A { get; set; } }
			public sealed class Drawer : BinaryVibrance.Vysara.DependencyObject { public BinaryVibrance.Vysara.ResourceDictionary? Resources { get; set; } }
			public sealed class Made : BinaryVibrance.Vysara.Controls.ContentControl { internal Made() { } }
			public static class Palette { public const string Title = "Title"; }
		}
		namespace BinaryVibrance.Vysara.Extensions
		{
			public sealed class Glow : BinaryVibrance.Vysara.DependencyObject
			{
				public static readonly BinaryVibrance.Vysara.DependencyProperty<Glow, float> RadiusProperty =
					BinaryVibrance.Vysara.DependencyProperty.RegisterAttached<Glow, float>("Radius", new BinaryVibrance.Vysara.PropertyMetadata<Glow, float>());
				public static void SetRadius(BinaryVibrance.Vysara.UIElement element, float value) => element.SetValue(RadiusProperty, value);
			}
		}
		""";

	private static string View(string body) => $$"""
		<StackPanel xmlns="https://github.com/AtomicBlom/Vysara/ui"
		            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
		            xmlns:vysara="https://github.com/AtomicBlom/Vysara/extensions"
		            xmlns:local="using:Demo"
		            xmlns:mc="http://schemas.openxmlformats.org/markup-compatibility/2006"
		            xmlns:d="http://schemas.microsoft.com/expression/blend/2008"
		            mc:Ignorable="d"
		            x:Class="Demo.V">
		  {{body}}
		</StackPanel>
		""";

	// A visual state on a named Border "Box" (inside a Canvas) whose storyboard holds `animations`.
	private static string States(string animations) => $$"""
		<Canvas><Border x:Name="Box" Width="10" Height="10" Background="Red" /></Canvas>
		<ContentControl>
		  <VisualStateManager.VisualStateGroups>
		    <VisualStateGroup x:Name="G">
		      <VisualState x:Name="A" />
		      <VisualState x:Name="B"><Storyboard>{{animations}}</Storyboard></VisualState>
		    </VisualStateGroup>
		  </VisualStateManager.VisualStateGroups>
		</ContentControl>
		""";

	// A text with one highlighter over `ranges`.
	private static string Highlighted(string ranges, string foreground = "Orange") => $"""
		<TextBlock Text="hi"><TextBlock.TextHighlighters><TextHighlighter Foreground="{foreground}"><TextHighlighter.Ranges>{ranges}</TextHighlighter.Ranges></TextHighlighter></TextBlock.TextHighlighters></TextBlock>
		""";

	// The contract's In forms.
	private static readonly (string Form, string Body)[] InForms =
	[
		("elements and attributes", """<Border Width="10" Background="#FF0000" HorizontalAlignment="Left" />"""),
		("x:Class and x:Name", """<TextBlock x:Name="Named" Text="hi" />"""),
		("x:FieldModifier", """<TextBlock x:Name="Shown" x:FieldModifier="Public" /><TextBlock x:Name="Kept" x:FieldModifier="private" Text="{x:Bind ViewModel.Caption, Mode=OneWay}" />"""),
		("a struct, and a constructor the view's assembly reaches", """<StackPanel.Resources><local:Pair x:Key="P" A="1" /></StackPanel.Resources><local:Made />"""),
		("x:Key", """<StackPanel.Resources><Style x:Key="K" TargetType="Border" /></StackPanel.Resources>"""),
		("x:DataType", """<ItemsControl><ItemsControl.ItemTemplate><DataTemplate x:DataType="local:Item"><TextBlock Text="{x:Bind Title}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>"""),
		("property element: value", """<Border><Border.Padding>1,2</Border.Padding></Border>"""),
		("property element: object", """<Border><Border.Child><TextBlock /></Border.Child></Border>"""),
		("property element: collection", """<StackPanel><StackPanel.Children><TextBlock /><TextBlock /></StackPanel.Children></StackPanel>"""),
		("property elements named through a base of the element's type, and through a type of the app's own", """<Border><FrameworkElement.Resources><Style x:Key="S" TargetType="Border" /></FrameworkElement.Resources></Border><Button><Control.Template><ControlTemplate><Border /></ControlTemplate></Control.Template></Button><ListView><ItemsControl.ItemTemplate><DataTemplate><TextBlock /></DataTemplate></ItemsControl.ItemTemplate><ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel /></ItemsPanelTemplate></ItemsControl.ItemsPanel></ListView><local:Item2Host><local:Item2Host.Resources><Style x:Key="S" TargetType="Border" /></local:Item2Host.Resources><local:Item2Host.Template><ControlTemplate><Border /></ControlTemplate></local:Item2Host.Template></local:Item2Host>"""),
		("property element: attached", """<Canvas><Border><Canvas.Left>4</Canvas.Left></Border></Canvas>"""),
		("content property", """<Border><TextBlock /></Border>"""),
		("attached property", """<Grid><Border Grid.Row="1" Grid.Column="0" /></Grid>"""),
		("event handler", """<Button Click="OnClick" />"""),
		("{x:Bind} OneTime", """<TextBlock Text="{x:Bind ViewModel.Caption}" />"""),
		("{x:Bind} OneWay deep path", """<TextBlock Text="{x:Bind ViewModel.Child.Name, Mode=OneWay}" />"""),
		("{x:Bind} TwoWay", """<TextBox Text="{x:Bind ViewModel.Caption, Mode=TwoWay}" />"""),
		("{x:Bind} FallbackValue and TargetNullValue", """<TextBlock Text="{x:Bind ViewModel.Caption, Mode=OneWay, FallbackValue=N/A, TargetNullValue=none}" />"""),
		("{x:Bind} a bool shown as a Visibility", """<TextBlock Visibility="{x:Bind Busy, Mode=OneWay}" />"""),
		("{x:Bind} function of paths", """<TextBlock Text="{x:Bind local:Fmt.Percent(Volume), Mode=OneWay}" /><TextBlock Visibility="{x:Bind local:Fmt.Any(ViewModel.Child.Name), FallbackValue=Collapsed}" />"""),
		("{x:Bind} a path from a static member, through its type's xmlns prefix", """<TextBlock Text="{x:Bind local:Palette.Title}" /><TextBlock Text="{x:Bind local:Defaults.Current.Caption, Mode=OneWay}" /><TextBlock Text="{x:Bind local:Fmt.Percent(local:Defaults.Level)}" /><Slider Value="{x:Bind local:Defaults.Level, Mode=TwoWay}" />"""),
		("{x:Bind} a path from a named element of the view, following its dependency property", """<TextBlock Text="{x:Bind Search.Text, Mode=OneWay}" /><TextBox x:Name="Search" /><Slider x:Name="Level" /><Slider Value="{x:Bind Level.Value, Mode=TwoWay}" />"""),
		("{x:Bind} function, a method of the view, of what a path reaches, or of the item", """<TextBlock Text="{x:Bind Shout(ViewModel.Caption), Mode=OneWay}" /><TextBox x:Name="Query" /><TextBlock Text="{x:Bind Query.Text.ToUpperInvariant(), Mode=OneWay}" /><ItemsControl ItemsSource="{x:Bind Rows}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="local:Row"><TextBlock Text="{x:Bind Describe()}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>"""),
		("VisualState.Setters, an attached property and a <Setter.Value> among them, beside a storyboard", """<Canvas><Border x:Name="Box" Width="10" Background="Red" /></Canvas><ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A" /><VisualState x:Name="B"><VisualState.Setters><Setter Target="Box.Opacity" Value="0.5" /><Setter Target="Box.(Canvas.Left)" Value="4" /><Setter Target="Box.Background"><Setter.Value><SolidColorBrush Color="Gold" /></Setter.Value></Setter></VisualState.Setters><Storyboard><DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Width" To="20" /></Storyboard></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>"""),
		("a Setter and an animation of one VisualState setting one property, the animation winning as in WinUI", """<Canvas><Border x:Name="Box" /></Canvas><ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><VisualState.Setters><Setter Target="Box.Opacity" Value="0" /></VisualState.Setters><Storyboard><DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="1" /></Storyboard></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>"""),
		("VisualStateGroup.Transitions: VisualTransition with From and To (matched ignoring case), GeneratedDuration, GeneratedEasingFunction and a Storyboard", """<Canvas><Border x:Name="Box" /></Canvas><ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualStateGroup.Transitions><VisualTransition From="A" To="B" GeneratedDuration="0:0:0.2"><VisualTransition.GeneratedEasingFunction><CubicEase EasingMode="EaseOut" /></VisualTransition.GeneratedEasingFunction><Storyboard><DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Width" To="20" Duration="0:0:0.2" /></Storyboard></VisualTransition><VisualTransition To="a" GeneratedDuration="0:0:0.1" /><VisualTransition><VisualTransition.Storyboard><Storyboard /></VisualTransition.Storyboard></VisualTransition></VisualStateGroup.Transitions><VisualState x:Name="A" /><VisualState x:Name="B"><VisualState.Setters><Setter Target="Box.Opacity" Value="0.5" /></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>"""),
		("{x:Bind} TwoWay IsChecked and a Slider's Value into a float","""<ToggleButton IsChecked="{x:Bind Busy, Mode=TwoWay}" /><Slider Value="{x:Bind Volume, Mode=TwoWay}" />"""),
		("{x:Bind} OneWay and TwoWay in a DataTemplate, nested in another", """<ItemsControl ItemsSource="{x:Bind Rows}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="local:Row"><StackPanel><ToggleButton IsChecked="{x:Bind On, Mode=TwoWay}" /><TextBlock Text="{x:Bind local:Fmt.Percent(Level), Mode=OneWay}" Visibility="{x:Bind On, Mode=OneWay}" /><ItemsControl ItemsSource="{x:Bind Children}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="local:Row"><TextBlock Text="{x:Bind Title, Mode=OneWay}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl></StackPanel></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>"""),
		("{x:Bind} the item itself, x:String", """<ItemsControl ItemsSource="{x:Bind Names}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="x:String"><TextBlock Text="{x:Bind}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>"""),
		("{x:Bind} on an attached property, OneTime and OneWay", """<Button ToolTipService.ToolTip="{x:Bind ViewModel.Caption}" /><Button ToolTipService.ToolTip="{x:Bind ViewModel.Caption, Mode=OneWay}" />"""),
		("{x:Bind} on an attached property in a ControlTemplate", """<ContentControl><ContentControl.Template><ControlTemplate TargetType="ContentControl"><Border ToolTipService.ToolTip="{x:Bind Tag}" /></ControlTemplate></ContentControl.Template></ContentControl>"""),
		("{StaticResource}", """<StackPanel.Resources><Style x:Key="S" TargetType="Border" /></StackPanel.Resources><Border Style="{StaticResource S}" />"""),
		("{TemplateBinding}", """<ContentControl><ContentControl.Template><ControlTemplate TargetType="ContentControl"><ContentPresenter Content="{TemplateBinding Content}" /></ControlTemplate></ContentControl.Template></ContentControl>"""),
		("{x:Null}", """<TextBlock Text="{x:Null}" />"""),
		("{x:Static}", """<TextBlock Text="{x:Static local:Palette.Title}" />"""),
		("{vysara:RootBind} from a DataTemplate to the view's root, and on the view", """<TextBlock x:Name="Caption" Text="{x:Bind ViewModel.Caption}" /><TextBlock Text="{vysara:RootBind ViewModel.Caption, Mode=OneWay}" /><ItemsControl ItemsSource="{x:Bind Names}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="x:String"><StackPanel><TextBlock Text="{vysara:RootBind ViewModel.Child.Name, Mode=OneWay}" /><TextBlock Text="{vysara:RootBind Caption.Text}" /><TextBlock Text="{vysara:RootBind Caption.Text, Mode=OneWay}" /><Button Tag="{x:Bind}" Content="{vysara:RootBind ViewModel.Caption}" /></StackPanel></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>"""),
		("Style, Setter and BasedOn", """<StackPanel.Resources><Style x:Key="A" TargetType="TextBlock"><Setter Property="FontSize" Value="12" /></Style><Style x:Key="B" TargetType="TextBlock" BasedOn="{StaticResource A}"><Setter Property="Canvas.Left"><Setter.Value>3</Setter.Value></Setter></Style></StackPanel.Resources>"""),
		("BasedOn a style for a base of the TargetType, from a merged dictionary and from an element above", """<StackPanel.Resources><ResourceDictionary><ResourceDictionary.MergedDictionaries><ResourceDictionary><Style x:Key="Any" TargetType="FrameworkElement"><Setter Property="Width" Value="12" /></Style></ResourceDictionary></ResourceDictionary.MergedDictionaries><Style x:Key="Card" TargetType="Border" BasedOn="{StaticResource Any}" /></ResourceDictionary></StackPanel.Resources><Border><Border.Resources><Style TargetType="Border" BasedOn="{StaticResource Card}" /></Border.Resources></Border>"""),
		("attached properties holding an object, on an element and from a style, and set by a style for the type they take", """<StackPanel.Resources><Style TargetType="TextBlock"><Setter Property="vysara:TextEffects.OutlineBrush"><Setter.Value><SolidColorBrush Color="Red" /></Setter.Value></Setter></Style><Style x:Key="Drawn" TargetType="Shape"><Setter Property="vysara:StrokeTrim.End" Value="0.5" /></Style><Style x:Key="Half" TargetType="Rectangle"><Setter Property="vysara:StrokeTrim.End" Value="0.5" /></Style></StackPanel.Resources><TextBlock Text="a"><vysara:TextEffects.OutlineBrush><SolidColorBrush Color="Red" /></vysara:TextEffects.OutlineBrush><ToolTipService.ToolTip><Border /></ToolTipService.ToolTip></TextBlock>"""),
		("a property a style names through its TargetType, a base of it, or another type that inherits it", """<StackPanel.Resources><Style TargetType="Slider"><Setter Property="Slider.Value" Value="1" /><Setter Property="UIElement.Opacity" Value="0.5" /><Setter Property="Button.Background" Value="Red" /></Style></StackPanel.Resources>"""),
		("resources on an object of the app's own that has them and is no element", """<StackPanel.Resources><local:Drawer x:Key="Drawer"><local:Drawer.Resources><Style x:Key="S" TargetType="Border" /><SolidColorBrush x:Key="B" Color="Red" /></local:Drawer.Resources></local:Drawer></StackPanel.Resources>"""),
		("DataTemplate", """<ContentPresenter><ContentPresenter.ContentTemplate><DataTemplate><TextBlock /></DataTemplate></ContentPresenter.ContentTemplate></ContentPresenter>"""),
		("ControlTemplate", """<ContentControl><ContentControl.Template><ControlTemplate><Border /></ControlTemplate></ContentControl.Template></ContentControl>"""),
		("ControlTemplate as a resource and from a style", """<StackPanel.Resources><ControlTemplate x:Key="Tab" TargetType="ContentControl"><ContentPresenter Content="{TemplateBinding Content}" FontSize="20" /></ControlTemplate><Style x:Key="Tabbed" TargetType="ContentControl"><Setter Property="Template"><Setter.Value><ControlTemplate><ContentPresenter Content="{TemplateBinding Content}" /></ControlTemplate></Setter.Value></Setter></Style></StackPanel.Resources><ContentControl Template="{StaticResource Tab}" /><ContentControl Style="{StaticResource Tabbed}" />"""),
		("visual states before the parts they name, with x:Name", """<ContentControl><ContentControl.Template><ControlTemplate TargetType="ContentControl"><Border><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A" /><VisualState x:Name="B"><Storyboard><ColorAnimation Storyboard.TargetName="Label" Storyboard.TargetProperty="(ContentPresenter.Foreground).(SolidColorBrush.Color)" To="White" /></Storyboard></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups><ContentPresenter x:Name="Label" Content="{TemplateBinding Content}" Foreground="Gray" /></Border></ControlTemplate></ContentControl.Template></ContentControl>"""),
		("inherited text properties and TextAlignment", """<ContentControl FontSize="18" Foreground="Gold"><TextBlock TextAlignment="Center" Text="a&#10;b" /></ContentControl><ContentPresenter FontSize="12" Foreground="Teal" /><TextBox FontSize="16" />"""),
		("ItemsPanelTemplate", """<ItemsControl><ItemsControl.ItemsPanel><ItemsPanelTemplate><VirtualizingStackPanel /></ItemsPanelTemplate></ItemsControl.ItemsPanel></ItemsControl>"""),
		("ResourceDictionary with inline merged dictionaries", """<StackPanel.Resources><ResourceDictionary><ResourceDictionary.MergedDictionaries><ResourceDictionary><Style x:Key="M" TargetType="Border" /></ResourceDictionary></ResourceDictionary.MergedDictionaries></ResourceDictionary></StackPanel.Resources>"""),
		("Grid row and column definitions", """<Grid><Grid.RowDefinitions><RowDefinition Height="Auto" /><RowDefinition Height="2*" /></Grid.RowDefinitions><Grid.ColumnDefinitions><ColumnDefinition Width="40" /><ColumnDefinition><ColumnDefinition.Width>Auto</ColumnDefinition.Width></ColumnDefinition></Grid.ColumnDefinitions></Grid>"""),
		("DoubleAnimation", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0.5" Duration="0:0:1" />""")),
		("ColorAnimation", States("""<ColorAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="(Border.Background).(SolidColorBrush.Color)" To="Blue" EnableDependentAnimation="True" />""")),
		("DoubleAnimationUsingKeyFrames", States("""<DoubleAnimationUsingKeyFrames Storyboard.TargetName="Box" Storyboard.TargetProperty="(UIElement.Opacity)"><LinearDoubleKeyFrame KeyTime="0:0:0" Value="1" /><DiscreteDoubleKeyFrame KeyTime="0:0:0.5" Value="0.5" /><EasingDoubleKeyFrame KeyTime="0:0:1" Value="0"><EasingDoubleKeyFrame.EasingFunction><QuadraticEase /></EasingDoubleKeyFrame.EasingFunction></EasingDoubleKeyFrame></DoubleAnimationUsingKeyFrames>""")),
		("easing functions", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="(Canvas.Left)" To="5"><DoubleAnimation.EasingFunction><BackEase Amplitude="0.3" /></DoubleAnimation.EasingFunction></DoubleAnimation><DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="(Canvas.Top)" To="5"><DoubleAnimation.EasingFunction><CubicEase EasingMode="EaseOut" /></DoubleAnimation.EasingFunction></DoubleAnimation>""")),
		("WinUI's other easing functions", States(string.Concat(
			new[] { """<SineEase EasingMode="EaseInOut" />""", "<QuarticEase />", "<QuinticEase />", "<CircleEase />", """<PowerEase Power="3" />""", """<ExponentialEase Exponent="4" />""", """<ElasticEase Oscillations="2" Springiness="4" />""", """<BounceEase Bounces="2" Bounciness="3" />""" }
				.Select(static ease => $"""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0"><DoubleAnimation.EasingFunction>{ease}</DoubleAnimation.EasingFunction></DoubleAnimation>""")))),
		("ObjectAnimationUsingKeyFrames", States("""<ObjectAnimationUsingKeyFrames Storyboard.TargetName="Box" Storyboard.TargetProperty="(UIElement.Visibility)"><DiscreteObjectKeyFrame KeyTime="0:0:0.25" Value="Collapsed" /></ObjectAnimationUsingKeyFrames><ObjectAnimationUsingKeyFrames Storyboard.TargetName="Box" Storyboard.TargetProperty="(Border.Background)"><ObjectAnimationUsingKeyFrames.KeyFrames><DiscreteObjectKeyFrame KeyTime="0" Value="Blue" /><DiscreteObjectKeyFrame KeyTime="0:0:0.5" Value="{x:Null}" /><DiscreteObjectKeyFrame KeyTime="0:0:1"><DiscreteObjectKeyFrame.Value><SolidColorBrush Color="Red" /></DiscreteObjectKeyFrame.Value></DiscreteObjectKeyFrame></ObjectAnimationUsingKeyFrames.KeyFrames></ObjectAnimationUsingKeyFrames>""")),
		("transform property paths", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="(UIElement.RenderTransform).(CompositeTransform.TranslateX)" To="5" /><DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="(UIElement.RenderTransform).(TranslateTransform.Y)" To="5" />""")),
		("brush property paths", States("""<ColorAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="(Border.Background).(SolidColorBrush.Color)" To="Blue" /><DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="(Border.Background).(Brush.Opacity)" To="0.5" />""")),
		("brushes from colour strings", """<Border Background="#FF0000" BorderBrush="Gold" /><TextBlock Foreground="CornflowerBlue" /><Button Background="#202020" Foreground="White" BorderBrush="Gray" />"""),
		("image sources bound from code", """<Image Source="{x:Bind Picture}" /><Image Source="{x:Bind Live}" /><Ellipse><Ellipse.Fill><ImageBrush ImageSource="{x:Bind Live}" /></Ellipse.Fill></Ellipse><Rectangle><Rectangle.Fill><ImageBrush ImageSource="{x:Bind Minimap}" Stretch="Uniform" /></Rectangle.Fill></Rectangle>"""),
		("brush elements", """<Border><Border.Background><SolidColorBrush Color="Red" Opacity="0.5" /></Border.Background></Border><Border><Border.Background><LinearGradientBrush StartPoint="0,0" EndPoint="1,0" SpreadMethod="Reflect" MappingMode="Absolute" ColorInterpolationMode="ScRgbLinearInterpolation"><GradientStop Color="Red" Offset="0" /><GradientStop Color="Blue" Offset="1" /></LinearGradientBrush></Border.Background></Border><TextBlock><TextBlock.Foreground><LinearGradientBrush><LinearGradientBrush.GradientStops><GradientStop Color="Red" /><GradientStop Color="Blue" Offset="1" /></LinearGradientBrush.GradientStops></LinearGradientBrush></TextBlock.Foreground></TextBlock><Border><Border.Background><ImageBrush Stretch="UniformToFill" AlignmentX="Left" AlignmentY="Bottom" /></Border.Background></Border>"""),
		("brush resources", """<StackPanel.Resources><Style x:Key="Tinted" TargetType="Border"><Setter Property="Background" Value="Teal" /><Setter Property="BorderBrush"><Setter.Value><SolidColorBrush Color="Gold" /></Setter.Value></Setter></Style></StackPanel.Resources><Border Style="{StaticResource Tinted}" />"""),
		("transforms", """<Border RenderTransformOrigin="0.5,0.5"><Border.RenderTransform><TransformGroup><TranslateTransform X="1" Y="2" /><ScaleTransform ScaleX="2" CenterX="5" /><RotateTransform Angle="45" /><SkewTransform AngleX="10" /><CompositeTransform Rotation="5" TranslateX="3" /><MatrixTransform Matrix="1,0,0,1,4,5" /></TransformGroup></Border.RenderTransform></Border>"""),
		("CornerRadius and BrushTransition", """<Border CornerRadius="4"><Border.BackgroundTransition><BrushTransition Duration="0:0:0.2" /></Border.BackgroundTransition></Border>"""),
		("XML namespaces: vysara: and using:", """<local:Item2Host /><Border vysara:Glow.Radius="2" />"""),
		("mc:Ignorable design-time markup", """<Border d:Width="100" Width="10"><d:Border.Padding>4</d:Border.Padding></Border>"""),
		("vysara: property path owner", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="(vysara:Glow.Radius)" To="5" />""")),
		("UIElement.Clip", """<Border><Border.Clip><RectangleGeometry Rect="0,0,10,10" /></Border.Clip></Border>"""),
		("Geometry.Transform", """<Border><Border.Clip><RectangleGeometry Rect="0,0,10,10"><RectangleGeometry.Transform><TranslateTransform X="2" /></RectangleGeometry.Transform></RectangleGeometry></Border.Clip></Border>"""),
		("geometry transform property path", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="(UIElement.Clip).(Geometry.Transform).(TranslateTransform.X)" To="5" />""")),
		("geometry elements", """<local:Shape2><local:Shape2.Data><GeometryGroup FillRule="Nonzero"><PathGeometry><PathFigure StartPoint="0,0" IsClosed="True"><LineSegment Point="1,0" /><PolyLineSegment Points="1,1 0,1" /><BezierSegment Point1="0,0" Point2="1,1" Point3="2,0" /><PolyBezierSegment Points="0,0 1,1 2,0" /><QuadraticBezierSegment Point1="1,1" Point2="2,0" /><PolyQuadraticBezierSegment Points="1,1 2,0" /><ArcSegment Point="3,3" Size="2,2" RotationAngle="10" IsLargeArc="True" SweepDirection="Clockwise" /></PathFigure></PathGeometry><RectangleGeometry Rect="0,0,2,2" /><EllipseGeometry Center="1,1" RadiusX="1" RadiusY="2" /><LineGeometry StartPoint="0,0" EndPoint="1,1" /></GeometryGroup></local:Shape2.Data></local:Shape2>"""),
		("path markup, point and number lists", """<local:Shape2 Data="F1 M 0,0 L 10,0 10,10 H 0 V 5 C 1,1 2,2 3,3 S 4,4 5,5 Q 1,1 2,2 T 3,3 A 2,2 0 0 1 4,4 Z m 1,1 l 1,1 z" Points="0,0 1,1" Dashes="2 1" />"""),
		("shapes and the stroke set", """<Canvas><Rectangle Width="10" Height="10" RadiusX="2" RadiusY="2" Fill="Red" Stroke="Blue" StrokeThickness="2" Stretch="Uniform" /><Ellipse Width="10" Height="10" Fill="Red" /><Line X1="0" Y1="0" X2="10" Y2="10" Stroke="Red" StrokeDashArray="2 1" StrokeDashOffset="1" StrokeDashCap="Round" /><Polyline Points="0,0 5,5 10,0" Stroke="Red" StrokeLineJoin="Bevel" StrokeMiterLimit="3" StrokeStartLineCap="Square" StrokeEndLineCap="Triangle" /><Polygon Points="0,0 5,5 10,0" Fill="Red" FillRule="Nonzero" /><Path Data="M 0,0 L 10,10" Stroke="Red" Stretch="UniformToFill" /><Path Stroke="Red"><Path.Data><EllipseGeometry RadiusX="2" RadiusY="2" /></Path.Data></Path></Canvas>"""),
		("shape property paths", """<Canvas><Rectangle x:Name="Card" Width="10" Height="10" Fill="Red" /><Line x:Name="Rule" X2="10" Stroke="Red" /><Path x:Name="Arrow" Data="M 0,0 L 10,10" Stroke="Red" /></Canvas><ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A" /><VisualState x:Name="B"><Storyboard><ColorAnimation Storyboard.TargetName="Card" Storyboard.TargetProperty="(Shape.Fill).(SolidColorBrush.Color)" To="Blue" /><DoubleAnimation Storyboard.TargetName="Card" Storyboard.TargetProperty="(Rectangle.RadiusX)" To="4" /><DoubleAnimation Storyboard.TargetName="Rule" Storyboard.TargetProperty="(Line.X2)" To="20" /><DoubleAnimation Storyboard.TargetName="Rule" Storyboard.TargetProperty="(Shape.StrokeThickness)" To="3" /><DoubleAnimation Storyboard.TargetName="Arrow" Storyboard.TargetProperty="(Path.Data).(Geometry.Transform).(RotateTransform.Angle)" To="90" /><DoubleAnimation Storyboard.TargetName="Rule" Storyboard.TargetProperty="(vysara:StrokeTrim.End)" To="1" /></Storyboard></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>"""),
		("the runtime's vysara: extensions","""<Border vysara:Clipping.ClipToBounds="True" /><ScrollViewer vysara:Scrolling.WheelScrollAmount="64" /><ItemsControl><ItemsControl.ItemsPanel><ItemsPanelTemplate><VirtualizingStackPanel vysara:Virtualization.RowHeight="32" /></ItemsPanelTemplate></ItemsControl.ItemsPanel></ItemsControl><Path Data="M 0,0 L 10,0" Stroke="Red" vysara:StrokeTrim.Start="0.1" vysara:StrokeTrim.End="0.9" vysara:StrokeTrim.Offset="0.2" vysara:StrokeBrushMapping.Mode="AlongLength" />"""),
		("Typography.NumeralAlignment", """<TextBlock Text="12" Typography.NumeralAlignment="Tabular" />"""),
		("TextBlock.TextHighlighters", """<TextBlock Text="your own warmth"><TextBlock.TextHighlighters><TextHighlighter Foreground="Orange"><TextHighlighter.Ranges><TextRange StartIndex="9" Length="6" /></TextHighlighter.Ranges></TextHighlighter></TextBlock.TextHighlighters></TextBlock>"""),
		("{StaticResource} on an object that is no element: from the markup above it, from the dictionary it is in, in a template", """<StackPanel.Resources><SolidColorBrush x:Key="Warm" Color="Orange" /><TextHighlighter x:Key="Mark" Foreground="{StaticResource Warm}" /></StackPanel.Resources>""" + Highlighted("""<TextRange Length="1" />""", "{StaticResource Warm}") + """<ContentControl><ContentControl.Template><ControlTemplate TargetType="ContentControl">""" + Highlighted("""<TextRange Length="1" />""", "{StaticResource Warm}") + """</ControlTemplate></ContentControl.Template></ContentControl>"""),
		("{StaticResource} on an object that is no element, with no resources above it", Highlighted("""<TextRange Length="1" />""", "{StaticResource Warm}")),
		("{StaticResource} with its key above it and a nearer one written after it, a style BasedOn one above it with its own key, and a ControlTemplate with its key written after it on its control", """<StackPanel.Resources><SolidColorBrush x:Key="Warm" Color="Orange" /><Style x:Key="Plain" TargetType="Border" /></StackPanel.Resources><Grid><Border Background="{StaticResource Warm}" /><Grid.Resources><SolidColorBrush x:Key="Warm" Color="Red" /><Style x:Key="Plain" TargetType="Border" BasedOn="{StaticResource Plain}" /></Grid.Resources></Grid><ContentControl><ContentControl.Template><ControlTemplate TargetType="ContentControl"><Border Background="{StaticResource Late}" /></ControlTemplate></ContentControl.Template><ContentControl.Resources><SolidColorBrush x:Key="Late" Color="Red" /></ContentControl.Resources></ContentControl>"""),
		("{StaticResource} in a DataTemplate and an ItemsPanelTemplate from the markup above them, in a template nested in another, and in one in a ControlTemplate", """<StackPanel.Resources><SolidColorBrush x:Key="Warm" Color="Orange" /></StackPanel.Resources><ItemsControl ItemsSource="{x:Bind Rows}"><ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Background="{StaticResource Warm}" /></ItemsPanelTemplate></ItemsControl.ItemsPanel><ItemsControl.ItemTemplate><DataTemplate x:DataType="local:Row"><StackPanel Background="{StaticResource Warm}"><StackPanel.Resources><SolidColorBrush x:Key="Cool" Color="Blue" /><Style x:Key="Tinted" TargetType="Border"><Setter Property="BorderBrush" Value="{StaticResource Warm}" /></Style></StackPanel.Resources><ItemsControl ItemsSource="{x:Bind Children, Mode=OneWay}"><ItemsControl.ItemTemplate><DataTemplate><Border Background="{StaticResource Cool}" Style="{StaticResource Tinted}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl></StackPanel></DataTemplate></ItemsControl.ItemTemplate></ItemsControl><ContentControl><ContentControl.Template><ControlTemplate TargetType="ContentControl"><ItemsControl><ItemsControl.ItemTemplate><DataTemplate><Border Background="{StaticResource Warm}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl></ControlTemplate></ContentControl.Template></ContentControl>"""),
		("{StaticResource} whose key only C# can supply, in an application's own control: on an element, in an ItemsPanelTemplate, in a DataTemplate and one nested in it, and in a ControlTemplate", """<local:Plate><StackPanel><Border Background="{StaticResource Given}" /><ItemsControl><ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Background="{StaticResource Given}" /></ItemsPanelTemplate></ItemsControl.ItemsPanel><ItemsControl.ItemTemplate><DataTemplate><local:Plate><ItemsControl><ItemsControl.ItemTemplate><DataTemplate><Border Background="{StaticResource Given}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl></local:Plate></DataTemplate></ItemsControl.ItemTemplate></ItemsControl></StackPanel></local:Plate><ContentControl><ContentControl.Template><ControlTemplate TargetType="ContentControl"><local:Plate><Border Background="{StaticResource Given}" /></local:Plate></ControlTemplate></ContentControl.Template></ContentControl>"""),
		("property element: a collection that adds more than one type", """<local:Shelf><local:Shelf.Goods><SolidColorBrush Color="Red" /><TextBlock /><Border /></local:Shelf.Goods></local:Shelf>"""),
		("property element: a collection that is an interface extending two", """<local:Shelf><local:Shelf.Mixed><SolidColorBrush Color="Red" /><TextBlock /></local:Shelf.Mixed></local:Shelf>"""),
		("property element: a collection whose Add is generic, and one whose Add takes params", """<local:Shelf><local:Shelf.Any><TextBlock /></local:Shelf.Any><local:Shelf.Many><SolidColorBrush Color="Red" /></local:Shelf.Many></local:Shelf>"""),
		("{x:Bind} on a TextHighlighter, and OneTime on a TextRange of a DataTemplate", """<ItemsControl ItemsSource="{x:Bind Rows}"><ItemsControl.ItemTemplate><DataTemplate x:DataType="local:Row">""" + Highlighted("""<TextRange StartIndex="{x:Bind Title.Length}" Length="1" />""", "{x:Bind Tint, Mode=OneWay}") + """</DataTemplate></ItemsControl.ItemTemplate></ItemsControl>"""),
		("ScrollViewer's scroll bar visibilities and scroll modes", """<ScrollViewer HorizontalScrollBarVisibility="Auto" VerticalScrollBarVisibility="Hidden" HorizontalScrollMode="Disabled" VerticalScrollMode="Auto" />"""),
		("Width and Height Auto, as a value and as an animation's key", """<Border Width="Auto" Height="Auto" />""" + States("""<ObjectAnimationUsingKeyFrames Storyboard.TargetName="Box" Storyboard.TargetProperty="(FrameworkElement.Width)"><DiscreteObjectKeyFrame KeyTime="0" Value="Auto" /></ObjectAnimationUsingKeyFrames>""")),
		("durations in WinUI's grammar", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0.5" Duration="0:0:0.25" BeginTime="00:00:01.5" /><DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="(Canvas.Left)" To="5" Duration="0" /><DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="(Canvas.Top)" To="5" Duration="1.02:03" BeginTime="0:00" />""")),
		("vysara:TextEffects.Transformer, with a transformer of the application's own, shared, bound, from a style and animated", """<StackPanel.Resources><local:Wave x:Key="Shared" Phase="2" /><Style x:Key="Waving" TargetType="TextBlock"><Setter Property="vysara:TextEffects.Transformer"><Setter.Value><local:Wave /></Setter.Value></Setter></Style></StackPanel.Resources><TextBlock x:Name="Line" Text="Go"><vysara:TextEffects.Transformer><local:Wave x:Name="Own" Phase="{x:Bind Volume, Mode=OneWay}" /></vysara:TextEffects.Transformer></TextBlock><TextBlock Style="{StaticResource Waving}" /><TextBlock vysara:TextEffects.Transformer="{StaticResource Shared}" /><ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A" /><VisualState x:Name="B"><Storyboard><DoubleAnimation Storyboard.TargetName="Own" Storyboard.TargetProperty="Phase" To="3" /><DoubleAnimation Storyboard.TargetName="Line" Storyboard.TargetProperty="(vysara:TextEffects.Transformer).(local:Wave.Phase)" To="3" /></Storyboard></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>"""),
		("vysara:TextEffects", """<TextBlock x:Name="Title" Text="Go" vysara:TextEffects.OutlineThickness="0.08" vysara:TextEffects.OutlineBrush="Black" vysara:TextEffects.ShadowOffset="0.05,0.1" vysara:TextEffects.ShadowSoftness="0.2" vysara:TextEffects.ShadowBrush="#80000000" /><ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A" /><VisualState x:Name="B"><Storyboard><DoubleAnimation Storyboard.TargetName="Title" Storyboard.TargetProperty="(vysara:TextEffects.OutlineThickness)" To="0.12" /><ColorAnimation Storyboard.TargetName="Title" Storyboard.TargetProperty="(vysara:TextEffects.OutlineBrush).(SolidColorBrush.Color)" To="Red" /></Storyboard></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>"""),
	];

	// The contract's Planned forms: named in it but not implemented yet. Each must be reported, not ignored.
	private static readonly (string Form, string Body, string Id)[] PlannedForms =
	[
		("{ThemeResource}", """<StackPanel.Resources><Style x:Key="T" TargetType="Border" /></StackPanel.Resources><Border Style="{ThemeResource T}" />""", "VYSARA007"),
		("ResourceDictionary Source", """<StackPanel.Resources><ResourceDictionary Source="Theme.xaml" /></StackPanel.Resources>""", "VYSARA020"),
	];

	// The WinUI forms the contract lists as Out, and forms whose meaning differs from WinUI's: each must be an error at its
	// line, never skipped.
	private static readonly (string Form, string Body, string Id)[] OutForms =
	[
		("x:Phase", """<TextBlock x:Phase="2" Text="hi" />""", "VYSARA025"),
		("an {x:Bind} converter", """<TextBlock Text="{x:Bind ViewModel.Caption, Converter=Upper}" />""", "VYSARA007"),
		("Mode=TwoWay on an attached property", """<Button ToolTipService.ToolTip="{x:Bind ViewModel.Caption, Mode=TwoWay}" />""", "VYSARA028"),
		("a literal argument to an {x:Bind} function", """<TextBlock Text="{x:Bind local:Fmt.Percent(0.5)}" />""", "VYSARA007"),
		("{Binding}, which reads a DataContext", """<TextBlock Text="{Binding ViewModel.Caption}" />""", "VYSARA007"),
		("{Binding ElementName=…}", """<TextBlock x:Name="Caption" /><TextBlock Text="{Binding ElementName=Caption, Path=Text}" />""", "VYSARA007"),
		("a {vysara:RootBind} converter", """<TextBlock Text="{vysara:RootBind ViewModel.Caption, Converter=Upper}" />""", "VYSARA007"),
		("{vysara:RootBind} in a ControlTemplate, which has no view's root", """<ContentControl><ContentControl.Template><ControlTemplate TargetType="ContentControl"><Border Tag="{vysara:RootBind ViewModel.Caption}" /></ControlTemplate></ContentControl.Template></ContentControl>""", "VYSARA025"),
		("a name the extension namespace does not hold, as a markup extension", """<TextBlock Text="{vysara:RootBinding ViewModel.Caption}" />""", "VYSARA022"),
		("Mode=OneWay on an {x:Bind} in a ControlTemplate", """<ContentControl><ContentControl.Template><ControlTemplate TargetType="ContentControl"><Border Opacity="{x:Bind Opacity, Mode=OneWay}" /></ControlTemplate></ContentControl.Template></ContentControl>""", "VYSARA025"),
		("x:Load", """<TextBlock x:Load="False" Text="hi" />""", "VYSARA025"),
		("x:DeferLoadStrategy", """<TextBlock x:DeferLoadStrategy="Lazy" Text="hi" />""", "VYSARA025"),
		("x:Class on an element other than the root", """<TextBlock x:Class="Demo.Other" />""", "VYSARA025"),
		("x: directive on an animation", States("""<DoubleAnimation x:Phase="1" Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0.5" />"""), "VYSARA025"),
		("x:DefaultBindMode on a DataTemplate", """<ItemsControl><ItemsControl.ItemTemplate><DataTemplate x:DataType="local:Item" x:DefaultBindMode="OneWay"><TextBlock Text="{x:Bind Title}" /></DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""", "VYSARA025"),
		("x:DataType on a ControlTemplate", """<ContentControl><ContentControl.Template><ControlTemplate x:DataType="local:Item"><Border /></ControlTemplate></ContentControl.Template></ContentControl>""", "VYSARA025"),
		("an x:FieldModifier WinUI doesn't take", """<TextBlock x:Name="Named" x:FieldModifier="sealed" />""", "VYSARA017"),
		("Name= on a visual state", """<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState Name="A" /></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA025"),
		("Name= on a visual state group", """<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup Name="G"><VisualState x:Name="A" /></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA025"),
		("Property on a visual state's Setter, a style's form", """<Canvas><Border x:Name="Box" /></Canvas><ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><VisualState.Setters><Setter Property="Opacity" Value="0" /></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA025"),
		("VisualState.StateTriggers", """<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><VisualState.StateTriggers><AdaptiveTrigger MinWindowWidth="720" /></VisualState.StateTriggers></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA025"),
		("a VisualTransition's From or To naming no state of its group, which WinUI takes as no constraint", """<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualStateGroup.Transitions><VisualTransition From="Nowhere" GeneratedDuration="0:0:0.2" /></VisualStateGroup.Transitions><VisualState x:Name="A" /></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA031"),
		("timing on a Storyboard", """<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><Storyboard RepeatBehavior="Forever" /></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA025"),
		("RowDefinition MinHeight", """<Grid><Grid.RowDefinitions><RowDefinition Height="*" MinHeight="40" /></Grid.RowDefinitions></Grid>""", "VYSARA025"),
		("RowDefinition MinHeight as a property element", """<Grid><Grid.RowDefinitions><RowDefinition><RowDefinition.MinHeight>40</RowDefinition.MinHeight></RowDefinition></Grid.RowDefinitions></Grid>""", "VYSARA025"),
		("a second root in a template", """<ContentControl><ContentControl.Template><ControlTemplate><Border /><Border /></ControlTemplate></ContentControl.Template></ContentControl>""", "VYSARA025"),
		("a second template in a template property", """<ItemsControl><ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel /></ItemsPanelTemplate><ItemsPanelTemplate><StackPanel /></ItemsPanelTemplate></ItemsControl.ItemsPanel></ItemsControl>""", "VYSARA020"),
		("a second storyboard in VisualState.Storyboard", """<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><VisualState.Storyboard><Storyboard /><Storyboard /></VisualState.Storyboard></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA020"),
		("a duration as a bare number (days in WinUI)", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0.5" Duration="2" />"""), "VYSARA012"),
		("a duration as m:s (hours and minutes in WinUI)", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0.5" Duration="0:30" />"""), "VYSARA012"),
		("a duration in .NET's d:h:m:s form, which WinUI doesn't read", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0.5" Duration="1:02:03:04" />"""), "VYSARA012"),
		("a duration as a fractional number", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0.5" Duration="1.5" />"""), "VYSARA012"),
		("a duration that is not a number", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0.5" Duration="NaN" />"""), "VYSARA012"),
		("a negative duration", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0.5" Duration="-0:0:1" />"""), "VYSARA012"),
		("a child its parent's content can't take", """<StackPanel><SolidColorBrush Color="Red" /></StackPanel>""", "VYSARA026"),
		("an object a collection can't take, in the collection's property element", """<StackPanel><StackPanel.Children><SolidColorBrush Color="Red" /></StackPanel.Children></StackPanel>""", "VYSARA026"),
		("an object that is no TextRange in a TextHighlighter's Ranges", Highlighted("""<SolidColorBrush Color="Red" />"""), "VYSARA026"),
		("an element of an abstract type", """<Border><Border.Background><Brush /></Border.Background></Border>""", "VYSARA025"),
		("an element with no parameterless constructor the generated class reaches", """<Image><Image.Source><vysara:HostImageSource /></Image.Source></Image>""", "VYSARA025"),
		("a property with no public setter, as in WinUI", """<ScrollViewer ExtentHeight="200" />""", "VYSARA004"),
		("a property whose setter the generated class can't reach", """<local:Plate Locked="1" />""", "VYSARA025"),
		("a property with an init-only setter", """<local:Plate><local:Plate.Depth>1</local:Plate.Depth></local:Plate>""", "VYSARA025"),
		("an {x:Bind} on a TextRange, a value the ranges copied before the binding is read", Highlighted("""<TextRange StartIndex="{x:Bind ViewModel.Child.Name.Length}" Length="1" />"""), "VYSARA025"),
		("a OneWay {x:Bind} on a TextRange in a DataTemplate", """<ItemsControl><ItemsControl.ItemTemplate><DataTemplate x:DataType="local:Item">""" + Highlighted("""<TextRange StartIndex="{x:Bind Title.Length, Mode=OneWay}" Length="1" />""") + """</DataTemplate></ItemsControl.ItemTemplate></ItemsControl>""", "VYSARA025"),
		("a {TemplateBinding} on a TextRange", """<ContentControl><ContentControl.Template><ControlTemplate TargetType="ContentControl">""" + Highlighted("""<TextRange StartIndex="{TemplateBinding TabIndex}" Length="1" />""") + """</ControlTemplate></ContentControl.Template></ContentControl>""", "VYSARA025"),
		("an animation's path to a TextHighlighter through its text block", Highlighted("""<TextRange Length="1" />""").Replace("<TextBlock Text", "<TextBlock x:Name=\"Line\" Text") + States("""<ColorAnimation Storyboard.TargetName="Line" Storyboard.TargetProperty="(TextBlock.TextHighlighters)[0].(TextHighlighter.Foreground).(SolidColorBrush.Color)" To="Blue" />"""), "VYSARA021"),
		("a TextHighlighter's Background, which Vysara does not paint", """<TextBlock Text="hi"><TextBlock.TextHighlighters><TextHighlighter Background="Red" /></TextBlock.TextHighlighters></TextBlock>""", "VYSARA004"),
		("an object of the wrong type in an attached property's element", """<TextBlock Text="a"><vysara:TextEffects.OutlineBrush><Border /></vysara:TextEffects.OutlineBrush></TextBlock>""", "VYSARA020"),
		("an attached property whose setter the view can't reach", """<Border local:Plate.Kept="1" />""", "VYSARA004"),
		("an object of the wrong type in a style's <Setter.Value>", """<StackPanel.Resources><Style TargetType="TextBlock"><Setter Property="vysara:TextEffects.OutlineBrush"><Setter.Value><Border /></Setter.Value></Setter></Style></StackPanel.Resources>""", "VYSARA020"),
		("an attached property set by a style whose TargetType it doesn't take", """<StackPanel.Resources><Style TargetType="Border"><Setter Property="vysara:TextEffects.OutlineThickness" Value="1" /></Style></StackPanel.Resources>""", "VYSARA004"),
		("an attached property set by a style for a base of the type it takes", """<StackPanel.Resources><Style x:Key="S" TargetType="FrameworkElement"><Setter Property="vysara:TextEffects.OutlineThickness" Value="1" /></Style></StackPanel.Resources>""", "VYSARA004"),
		("an attached property set by a visual state on an element of a base of the type it takes", """<ContentControl x:Name="Box"><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><VisualState.Setters><Setter Target="Box.(local:Plate.Tilt)" Value="1" /></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA021"),
		("visual states on an object that is no element", """<Border><Border.Background><SolidColorBrush><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G" /></VisualStateManager.VisualStateGroups></SolidColorBrush></Border.Background></Border>""", "VYSARA004"),
		("a property a style names through a type its TargetType isn't", """<StackPanel.Resources><Style TargetType="Border"><Setter Property="TextBlock.FontSize" Value="12" /></Style></StackPanel.Resources>""", "VYSARA018"),
		("a property a style for a base of the type that has it names through that type", """<StackPanel.Resources><Style x:Key="S" TargetType="FrameworkElement"><Setter Property="Control.Background" Value="Red" /></Style></StackPanel.Resources>""", "VYSARA018"),
		("a property of a type derived from the element's, set by a visual state", """<ContentControl x:Name="Box"><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><VisualState.Setters><Setter Target="Box.(local:Plate.Lean)" Value="1" /></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA021"),
		("a property of a type derived from the element's, animated", """<ContentControl x:Name="Box"><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><Storyboard><DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="(local:Plate.Lean)" To="1" /></Storyboard></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA021"),
		("Grid column definitions on an element that is no Grid", """<StackPanel><Grid.ColumnDefinitions><ColumnDefinition /></Grid.ColumnDefinitions></StackPanel>""", "VYSARA004"),
		("Grid row definitions on an element that is no Grid", """<Border><Grid.RowDefinitions><RowDefinition Height="Auto" /></Grid.RowDefinitions></Border>""", "VYSARA004"),
		("resources on an object that is no element", """<Border><Border.Background><SolidColorBrush><SolidColorBrush.Resources><Style x:Key="S" TargetType="Border" /></SolidColorBrush.Resources></SolidColorBrush></Border.Background></Border>""", "VYSARA004"),
		("resources named through a type the element isn't", """<Border><Grid.Resources><Style x:Key="S" TargetType="Border" /></Grid.Resources></Border>""", "VYSARA004"),
		("a template named through a type the control isn't", """<Button><Slider.Template><ControlTemplate><Border /></ControlTemplate></Slider.Template></Button>""", "VYSARA004"),
		("a property element named through a base of the element's type that doesn't have the property", """<Border><UIElement.Background>Red</UIElement.Background></Border>""", "VYSARA004"),
		("a composition type, which the default namespace does not map", """<StackPanel><CompositionColorBrush /></StackPanel>""", "VYSARA003"),
		("Mode=OneWay through an element's member that is no dependency property, which WinUI's x:Bind reads once", """<ScrollViewer x:Name="Scroller" /><Border Width="{x:Bind Scroller.VerticalOffset, Mode=OneWay}" />""", "VYSARA025"),
		("an element named Bindings in a view with {x:Bind}s, the name WinUI's gives the member holding them", """<TextBlock x:Name="Bindings" Text="{x:Bind ViewModel.Caption}" />""", "VYSARA032"),
		("an attribute a Style doesn't take", """<StackPanel.Resources><Style TargetType="Border" Nope="1" /></StackPanel.Resources>""", "VYSARA004"),
		("an attached property on a Style, which is no element", """<StackPanel.Resources><Style TargetType="Border" Grid.Row="1" /></StackPanel.Resources>""", "VYSARA004"),
		("x:Name on a Style, which x:Key names", """<StackPanel.Resources><Style x:Name="S" TargetType="Border" /></StackPanel.Resources>""", "VYSARA025"),
		("an attribute a style's Setter doesn't take", """<StackPanel.Resources><Style TargetType="Border"><Setter Property="Opacity" Value="1" Nope="1" /></Style></StackPanel.Resources>""", "VYSARA004"),
		("an attached property on a style's Setter, which is no element", """<StackPanel.Resources><Style TargetType="Border"><Setter Property="Opacity" Value="1" Grid.Row="1" /></Style></StackPanel.Resources>""", "VYSARA004"),
		("Target on a style's Setter, a visual state's form", """<StackPanel.Resources><Style TargetType="Border"><Setter Target="Box.Opacity" Value="1" /></Style></StackPanel.Resources>""", "VYSARA025"),
		("a second <Setter.Value> in a style's Setter", """<StackPanel.Resources><Style TargetType="Border"><Setter Property="Opacity"><Setter.Value>1</Setter.Value><Setter.Value>0</Setter.Value></Setter></Style></StackPanel.Resources>""", "VYSARA020"),
		("an attribute on a <Setter.Value>", """<StackPanel.Resources><Style TargetType="Border"><Setter Property="Opacity"><Setter.Value Nope="1">1</Setter.Value></Setter></Style></StackPanel.Resources>""", "VYSARA025"),
		("an attribute on a property element", """<Border><Border.Padding Nope="1">1</Border.Padding></Border>""", "VYSARA025"),
		("an attribute on an attached property's element", """<TextBlock Text="a"><vysara:TextEffects.OutlineBrush Nope="1"><SolidColorBrush Color="Red" /></vysara:TextEffects.OutlineBrush></TextBlock>""", "VYSARA025"),
		("a style based on one for a type that isn't its TargetType or a base of it", """<StackPanel.Resources><Style x:Key="A" TargetType="TextBlock" /><Style TargetType="Border" BasedOn="{StaticResource A}" /></StackPanel.Resources>""", "VYSARA012"),
		("a style based on a resource that is no style", """<StackPanel.Resources><SolidColorBrush x:Key="A" Color="Red" /><Style TargetType="Border" BasedOn="{StaticResource A}" /></StackPanel.Resources>""", "VYSARA012"),
		("a Storyboard.TargetProperty that names its owner, with no Storyboard.TargetName", States("""<DoubleAnimation Storyboard.TargetProperty="(UIElement.Opacity)" To="0.5" />"""), "VYSARA021"),
		("an animation with no Storyboard.TargetProperty", States("""<DoubleAnimation Storyboard.TargetName="Box" To="0.5" />"""), "VYSARA020"),
		("a property set as an attribute and as a property element", """<Border Padding="1"><Border.Padding>2</Border.Padding></Border>""", "VYSARA025"),
		("an attached property set as an attribute and as a property element", """<Border Canvas.Left="1"><Canvas.Left>2</Canvas.Left></Border>""", "VYSARA025"),
		("a property element given twice", """<Border><Border.Padding>1</Border.Padding><Border.Padding>2</Border.Padding></Border>""", "VYSARA025"),
		("a second child of an element that holds one", """<Border><TextBlock /><TextBlock /></Border>""", "VYSARA025"),
		("content beside the attribute that sets it", """<Button Content="a"><TextBlock /></Button>""", "VYSARA025"),
		("text in a Style", """<StackPanel.Resources><Style TargetType="Border">text</Style></StackPanel.Resources>""", "VYSARA025"),
		("text in a style's Setter", """<StackPanel.Resources><Style TargetType="Border"><Setter Property="Opacity" Value="1">text</Setter></Style></StackPanel.Resources>""", "VYSARA025"),
		("text in <X.Resources>", """<StackPanel.Resources>text</StackPanel.Resources>""", "VYSARA025"),
		("text in a ResourceDictionary", """<StackPanel.Resources><ResourceDictionary>text</ResourceDictionary></StackPanel.Resources>""", "VYSARA025"),
		("text in <ResourceDictionary.MergedDictionaries>", """<StackPanel.Resources><ResourceDictionary><ResourceDictionary.MergedDictionaries>text</ResourceDictionary.MergedDictionaries></ResourceDictionary></StackPanel.Resources>""", "VYSARA025"),
		("text in <Grid.RowDefinitions>", """<Grid><Grid.RowDefinitions>text<RowDefinition /></Grid.RowDefinitions></Grid>""", "VYSARA025"),
		("text in <VisualStateManager.VisualStateGroups>", """<ContentControl><VisualStateManager.VisualStateGroups>text</VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA025"),
		("text in a VisualStateGroup", """<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G">text</VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA025"),
		("text in a VisualState", """<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A">text</VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA025"),
		("text in a RowDefinition", """<Grid><Grid.RowDefinitions><RowDefinition>text</RowDefinition></Grid.RowDefinitions></Grid>""", "VYSARA025"),
		("text in <VisualState.Setters>", """<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><VisualState.Setters>text</VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA025"),
		("text in a VisualTransition", """<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualStateGroup.Transitions><VisualTransition>text</VisualTransition></VisualStateGroup.Transitions></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA025"),
		("text in <X.Template>", """<ContentControl><ContentControl.Template>text</ContentControl.Template></ContentControl>""", "VYSARA025"),
		("text in a visual state's Setter", """<Border x:Name="Box"><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><VisualState.Setters><Setter Target="Box.Opacity" Value="1">text</Setter></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></Border>""", "VYSARA025"),
		("text in a Storyboard", States("text"), "VYSARA025"),
		("text in an animation", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0.5">text</DoubleAnimation>"""), "VYSARA025"),
		("text in a keyframe animation", States("""<DoubleAnimationUsingKeyFrames Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity">text<LinearDoubleKeyFrame KeyTime="0:0:1" Value="1" /></DoubleAnimationUsingKeyFrames>"""), "VYSARA025"),
		("text in a key frame", States("""<DoubleAnimationUsingKeyFrames Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity"><LinearDoubleKeyFrame KeyTime="0:0:1" Value="1">text</LinearDoubleKeyFrame></DoubleAnimationUsingKeyFrames>"""), "VYSARA025"),
		("text in an easing function", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0.5"><DoubleAnimation.EasingFunction><CubicEase>text</CubicEase></DoubleAnimation.EasingFunction></DoubleAnimation>"""), "VYSARA025"),
		("an easing function's property as a property element", States("""<DoubleAnimation Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0.5"><DoubleAnimation.EasingFunction><CubicEase><CubicEase.EasingMode>EaseIn</CubicEase.EasingMode></CubicEase></DoubleAnimation.EasingFunction></DoubleAnimation>"""), "VYSARA025"),
		("text in a template", """<ContentControl><ContentControl.Template><ControlTemplate>text<Border /></ControlTemplate></ContentControl.Template></ContentControl>""", "VYSARA025"),
		("an attribute a ResourceDictionary doesn't have", """<StackPanel.Resources><ResourceDictionary Nope="1" /></StackPanel.Resources>""", "VYSARA004"),
		("an attached property on a ResourceDictionary, which is no element", """<StackPanel.Resources><ResourceDictionary Grid.Row="1" /></StackPanel.Resources>""", "VYSARA004"),
		("two resources with one x:Key in one dictionary", """<StackPanel.Resources><SolidColorBrush x:Key="A" Color="Red" /><SolidColorBrush x:Key="A" Color="Blue" /></StackPanel.Resources>""", "VYSARA025"),
		("two styles for one type with no x:Key in one dictionary", """<StackPanel.Resources><Style TargetType="Border" /><Style TargetType="Border" /></StackPanel.Resources>""", "VYSARA025"),
		("two Setters for one property in a style, which WinUI takes the later of", """<StackPanel.Resources><Style TargetType="Border"><Setter Property="Opacity" Value="1" /><Setter Property="Opacity" Value="0" /></Style></StackPanel.Resources>""", "VYSARA025"),
		("two visual states with one name on one element", """<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A" /><VisualState x:Name="A" /></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA025"),
		("a {StaticResource} whose key is written only after the element that names it", """<Border Background="{StaticResource Late}" /><StackPanel.Resources><SolidColorBrush x:Key="Late" Color="Red" /></StackPanel.Resources>""", "VYSARA033"),
		("a {StaticResource} whose key is written only after the DataTemplate that names it", """<ItemsControl><ItemsControl.ItemTemplate><DataTemplate><Border Background="{StaticResource Late}" /></DataTemplate></ItemsControl.ItemTemplate><ItemsControl.Resources><SolidColorBrush x:Key="Late" Color="Red" /></ItemsControl.Resources></ItemsControl>""", "VYSARA033"),
		("a {StaticResource} whose key is written only after the ItemsPanelTemplate that names it", """<ItemsControl><ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Background="{StaticResource Late}" /></ItemsPanelTemplate></ItemsControl.ItemsPanel></ItemsControl><StackPanel.Resources><SolidColorBrush x:Key="Late" Color="Red" /></StackPanel.Resources>""", "VYSARA033"),
		("a style BasedOn one written after it in the same dictionary, which WinUI finds", """<Grid><Grid.Resources><Style x:Key="B" TargetType="TextBlock" BasedOn="{StaticResource A}" /><Style x:Key="A" TargetType="TextBlock" /></Grid.Resources></Grid>""", "VYSARA033"),
		("a style BasedOn its own key, with none above it", """<Grid><Grid.Resources><Style x:Key="A" TargetType="TextBlock" BasedOn="{StaticResource A}" /></Grid.Resources></Grid>""", "VYSARA033"),
	];

	// Forms that build with one warning: WinUI's that change nothing the view shows by being ignored, and mistakes that the
	// application's C# may make right.
	private static readonly (string Form, string Body, string Id)[] WarnedForms =
	[
		("x:Uid, whose text shows as the markup writes it", """<TextBlock x:Uid="Greeting" Text="hi" />""", "VYSARA013"),
		("x:Uid on an animation", States("""<DoubleAnimation x:Uid="Fade" Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0.5" />"""), "VYSARA013"),
		("x:Name on a RowDefinition, which WinUI makes a field for", """<Grid><Grid.RowDefinitions><RowDefinition x:Name="Top" Height="40" /></Grid.RowDefinitions></Grid>""", "VYSARA013"),
		("x:Name on a Storyboard", """<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><Storyboard x:Name="Fade" /></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA013"),
		("x:Name on an animation", States("""<DoubleAnimation x:Name="Fade" Storyboard.TargetName="Box" Storyboard.TargetProperty="Opacity" To="0.5" />"""), "VYSARA013"),
		("x:Name on a visual state's Setter", """<Border x:Name="Box"><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><VisualState.Setters><Setter x:Name="Faint" Target="Box.Opacity" Value="0.5" /></VisualState.Setters></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></Border>""", "VYSARA013"),
		("x:Name on a style's Setter", """<StackPanel.Resources><Style TargetType="Border"><Setter x:Name="Faint" Property="Opacity" Value="0.5" /></Style></StackPanel.Resources>""", "VYSARA013"),
		("x:Key on an element in a panel, which WinUI does nothing with", """<Border x:Key="Keyed" />""", "VYSARA013"),
		("x:Key on a Storyboard", """<ContentControl><VisualStateManager.VisualStateGroups><VisualStateGroup x:Name="G"><VisualState x:Name="A"><Storyboard x:Key="Fade" /></VisualState></VisualStateGroup></VisualStateManager.VisualStateGroups></ContentControl>""", "VYSARA013"),
		("a {StaticResource} whose key is written only after it, on an application's own control, which may have one of its own", """<local:Plate Background="{StaticResource Late}" /><StackPanel.Resources><SolidColorBrush x:Key="Late" Color="Red" /></StackPanel.Resources>""", "VYSARA034"),
		("a {StaticResource} whose key is written only after it, on an element that an application's attached property is set on, whose setter may give it one", """<Grid vysara:Glow.Radius="1" Background="{StaticResource Late}"><Grid.Resources><SolidColorBrush x:Key="Late" Color="Red" /></Grid.Resources></Grid>""", "VYSARA034"),
		("a style BasedOn one written after it in the dictionary of an application's own control", """<local:Plate><local:Plate.Resources><Style x:Key="B" TargetType="TextBlock" BasedOn="{StaticResource A}" /><Style x:Key="A" TargetType="TextBlock" /></local:Plate.Resources></local:Plate>""", "VYSARA034"),
	];

	[Test]
	public void Every_warned_form_builds_with_one_warning()
	{
		var failures = new List<string>();
		foreach (var (form, body, id) in WarnedForms)
		{
			var xaml = View(body);
			var diagnostics = XamlGeneratorHarness.Run(xaml, CodeBehind).Diagnostics;
			if (diagnostics.Select(d => d.Id).ToArray() is not [var only] || only != id || diagnostics[0].Severity != DiagnosticSeverity.Warning)
				failures.Add($"{form}: expected one {id} warning, got {string.Join("; ", diagnostics.Select(d => $"{d.Id} {d.GetMessage()}"))}");
			else if (XamlGeneratorHarness.CompileErrors(xaml, CodeBehind) is { Length: > 0 } errors)
				failures.Add($"{form}: does not compile: {string.Join("; ", errors.Select(e => e.GetMessage()))}");
		}
		failures.ShouldBeEmpty();
	}

	[Test]
	public void Every_out_form_is_an_error_at_its_line()
	{
		var failures = new List<string>();
		foreach (var (form, body, id) in OutForms)
		{
			var diagnostics = XamlGeneratorHarness.Run(View(body), CodeBehind).Diagnostics;
			if (diagnostics.Select(d => d.Id).ToArray() is not [var only] || only != id || diagnostics[0].Severity != DiagnosticSeverity.Error)
				failures.Add($"{form}: expected one {id} error, got {string.Join("; ", diagnostics.Select(d => $"{d.Id} {d.GetMessage()}"))}");
		}
		failures.ShouldBeEmpty();
	}

	[Test]
	public void Every_published_form_generates_with_no_diagnostic_and_compiles()
	{
		var failures = new List<string>();
		foreach (var (form, body) in InForms)
		{
			var xaml = View(body);
			var diagnostics = XamlGeneratorHarness.Run(xaml, CodeBehind + ExtraTypes).Diagnostics;
			if (diagnostics.Length > 0)
			{
				failures.Add($"{form}: {string.Join("; ", diagnostics.Select(d => $"{d.Id} {d.GetMessage()}"))}");
				continue;
			}
			var errors = XamlGeneratorHarness.CompileErrors(xaml, CodeBehind + ExtraTypes);
			if (errors.Length > 0)
				failures.Add($"{form}: does not compile: {string.Join("; ", errors.Select(e => e.GetMessage()))}");
		}
		failures.ShouldBeEmpty();
	}

	[Test]
	public void Every_planned_form_is_reported_not_dropped()
	{
		foreach (var (form, body, id) in PlannedForms)
		{
			var diagnostics = XamlGeneratorHarness.Run(View(body), CodeBehind).Diagnostics;
			diagnostics.Select(d => d.Id).ShouldBe([id], form);
			diagnostics[0].Severity.ShouldBe(DiagnosticSeverity.Error, form);
		}
	}

	// Controls in the using: namespace: one for the XML-namespace form, and one with the geometry value types for the
	// geometry forms, which no runtime element takes yet. The view's image sources, which markup binds and code makes.
	private const string ExtraTypes = """
		namespace Demo
		{
			public partial class V
			{
				public BinaryVibrance.Vysara.Media.Imaging.BitmapSource Picture { get; } = BinaryVibrance.Vysara.Media.Imaging.BitmapSource.FromRgba8(1, 1, new byte[4]);
				public BinaryVibrance.Vysara.Media.Imaging.WriteableBitmap Live { get; } = new(2, 2);
				public BinaryVibrance.Vysara.Extensions.HostImageSource Minimap { get; } = new("minimap", 32, 16);
			}
			public sealed class Item2Host : BinaryVibrance.Vysara.Controls.ContentControl { }
			public partial class V
			{
				public bool Busy { get; set; }
				public float Volume { get; set; }
				public System.Collections.Generic.List<Row> Rows { get; } = new();
				public System.Collections.Generic.List<string> Names { get; } = new();
				private string Shout(string text) => text.ToUpperInvariant();
			}
			public sealed class Row : System.ComponentModel.INotifyPropertyChanged
			{
				public string Title { get; set; } = "";
				public bool On { get; set; }
				public float Level { get; set; }
				public System.Collections.Generic.List<Row> Children { get; } = new();
				public string Describe() => Title;
				public BinaryVibrance.Vysara.Media.Brush? Tint { get; set; }
				public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
			}
			public static class Fmt
			{
				public static string Percent(float value) => value.ToString();
				public static bool Any(string? text) => !string.IsNullOrEmpty(text);
			}
			public static class Defaults
			{
				public static Vm Current { get; } = new();
				public static float Level { get; set; }
			}
			public sealed class Wave : BinaryVibrance.Vysara.Extensions.TextTransformer
			{
				public static readonly BinaryVibrance.Vysara.DependencyProperty<Wave, float> PhaseProperty =
					BinaryVibrance.Vysara.DependencyProperty.Register("Phase", new BinaryVibrance.Vysara.PropertyMetadata<Wave, float> { Invalidates = BinaryVibrance.Vysara.InvalidationFlags.Render });
				public float Phase { get => GetValue(PhaseProperty); set => SetValue(PhaseProperty, value); }
				public override void Transform(in BinaryVibrance.Vysara.Composition.GlyphPlacement glyph, System.Collections.Generic.List<BinaryVibrance.Vysara.Composition.GlyphAppearance> appearances) =>
					appearances.Add(new BinaryVibrance.Vysara.Composition.GlyphAppearance());
			}
			public sealed class Shape2 : BinaryVibrance.Vysara.Controls.ContentControl
			{
				public BinaryVibrance.Vysara.Media.Geometry? Data { get; set; }
				public BinaryVibrance.Vysara.Media.PointCollection Points { get; set; } = new();
				public BinaryVibrance.Vysara.Media.DoubleCollection Dashes { get; set; } = new();
			}
			public sealed class Shelf : BinaryVibrance.Vysara.Controls.ContentControl { public Goods Goods { get; } = new(); public IMixed Mixed { get; } = null!; public Any Any { get; } = new(); public Many Many { get; } = new(); }
			public class Texts { public void Add(BinaryVibrance.Vysara.Controls.TextBlock text) { } }
			public sealed class Goods : Texts { public void Add(BinaryVibrance.Vysara.Media.Brush brush) { } public void Add(BinaryVibrance.Vysara.Controls.Border border, int at = 0) { } }
			public interface IMixed : System.Collections.Generic.ICollection<BinaryVibrance.Vysara.Media.Brush>, System.Collections.Generic.ICollection<BinaryVibrance.Vysara.Controls.TextBlock> { }
			public sealed class Any { public void Add<T>(T item) { } }
			public sealed class Many { public void Add(params BinaryVibrance.Vysara.Media.Brush[] brushes) { } }
		}
		""";
}
