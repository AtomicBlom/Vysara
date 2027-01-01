using BinaryVibrance.Vysara.Animation;
using BinaryVibrance.Vysara.Composition;
using BinaryVibrance.Vysara.Input;
using BinaryVibrance.Vysara.Media;
using BinaryVibrance.Vysara.RoutedEvents;

namespace BinaryVibrance.Vysara.Controls;

/// <summary>
/// A single-line editable text field. Consumes the host's <see cref="UIElement.CharacterReceived"/>
/// and <see cref="UIElement.KeyDown"/> events (the input pipeline already routes them to the focused element) to
/// drive a caret + selection over <see cref="Text"/>: insert/overtype, Backspace/Delete, arrow/Home/End motion
/// (Shift extends the selection, and Ctrl goes or deletes a word at a time), Select-All, and cut/copy/paste through a
/// process-wide clipboard (an OS clipboard is a later host seam). <see cref="Text"/> is a dependency property with a
/// <see cref="TextChanged"/> event, so it participates in TwoWay <c>{x:Bind}</c>. IME is deferred — committed
/// characters only.
/// </summary>
public sealed class TextBox : Control
{
	private static string _clipboard = string.Empty;
	private static readonly Thickness Pad = new(4f, 2f);

	// Chrome that reacts to interaction: the resting border/background are the public Background/BorderBrush, or the
	// built-in look's where those are unset; hover brightens the border and focus swaps in an accent border (thicker)
	// over a slightly lifted background. Shared paint, never changed.
	private static readonly CompositionColorBrush RestBackground = new(HdrColor.FromRgb(30, 30, 38));
	private static readonly CompositionColorBrush RestBorder = new(HdrColor.FromRgb(90, 90, 105));
	private static readonly CompositionColorBrush HoverBorder = new(HdrColor.FromRgb(130, 130, 150));
	private static readonly CompositionColorBrush FocusBorder = new(HdrColor.FromRgb(80, 150, 240));
	private static readonly CompositionColorBrush FocusBackground = new(HdrColor.FromRgb(36, 38, 48));
	private static readonly SolidColorBrush TextForeground = Brush.Sealed(HdrColor.FromRgb(235, 235, 240));
	private static readonly SolidColorBrush NoText = Brush.Sealed(new HdrColor(0f, 0f, 0f, 0f));

	// The Windows caret cadence: solid through a half-period, then hidden through the next, repeating. The short ramp
	// keeps it an effectively hard on/off (a fade would read as a pulse, not a caret).
	private const double CaretBlinkHalfSeconds = 0.53;
	private const double CaretBlinkRampSeconds = 0.04;

	public static readonly DependencyProperty<TextBox, string> TextProperty =
		DependencyProperty.Register<TextBox, string>(nameof(Text),
			new PropertyMetadata<TextBox, string> { DefaultValue = "", Invalidates = InvalidationFlags.Measure, PropertyChanged = static (t, _, _) => t.OnTextChanged() });

	private static readonly SolidColorBrush CaretBrush = Brush.Sealed(HdrColor.FromRgb(230, 230, 235));
	private static readonly SolidColorBrush SelectionBrush = Brush.Sealed(HdrColor.FromRgb(60, 110, 200));

	private readonly TextBlock _textBlock = new() { Foreground = TextForeground };
	private readonly Border _caretVisual = new() { Background = CaretBrush };
	private readonly Border _selectionHighlight = new() { Background = SelectionBrush, Visibility = Visibility.Collapsed };
	// VisualChildren: the three fixed parts, in draw order, made once.
	private readonly UIElement[] _visualChildren;

	private int _caret;
	private int _anchor;
	private bool _focused;
	private bool _pointerOver;
	private float _scrollOffset; // horizontal scroll (DIPs) keeping the caret inside the viewport
	private readonly Storyboard _caretBlink;

	public TextBox()
	{
		_visualChildren = [_selectionHighlight, _textBlock, _caretVisual];
		AdoptChild(_selectionHighlight);
		AdoptChild(_textBlock);
		AdoptChild(_caretVisual);
		InheritedText.GiveBuiltInLook(this); // once its text is a child, which takes it
		_caretVisual.Visibility = Visibility.Collapsed;
		_caretBlink = BuildCaretBlink();
		ClipToBounds = true; // long text scrolls within the field instead of spilling past its border

		AddHandler(CharacterReceivedEvent, OnCharacterReceived);
		AddHandler(KeyDownEvent, OnKeyDown);
		AddHandler(GotFocusEvent, OnGotFocus);
		AddHandler(LostFocusEvent, OnLostFocus);
		AddHandler(PointerEnteredEvent, OnPointerEntered);
		AddHandler(PointerExitedEvent, OnPointerExited);
	}

	public string Text
	{
		get => GetValue(TextProperty);
		set => SetValue(TextProperty, value);
	}

	/// <summary>The caret position (also the moving end of a selection). Code outside places the caret with
	/// <see cref="Select"/> or <see cref="SelectionStart"/>, as in WinUI.</summary>
	internal int CaretIndex
	{
		get => _caret;
		set => MoveCaret(value, extend: false);
	}

	/// <summary>Where the selection starts. Setting it moves the selection and keeps its length.</summary>
	public int SelectionStart
	{
		get => Math.Min(_anchor, _caret);
		set => Select(value, SelectionLength);
	}

	/// <summary>How many characters are selected. Setting it keeps the selection's start.</summary>
	public int SelectionLength
	{
		get => Math.Abs(_caret - _anchor);
		set => Select(SelectionStart, value);
	}

	/// <summary>Select <paramref name="length"/> characters from <paramref name="start"/>, leaving the caret at the end of
	/// the selection; a length of 0 just places the caret. Both are clamped to the text.</summary>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="start"/> or <paramref name="length"/> is negative.</exception>
	public void Select(int start, int length)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(start);
		ArgumentOutOfRangeException.ThrowIfNegative(length);
		MoveCaret(start, extend: false);
		MoveCaret(start + length, extend: true);
	}

	public event EventHandler? TextChanged;

	public void SelectAll()
	{
		_anchor = 0;
		_caret = Text.Length;
		RestartCaretBlink();
		InvalidateArrange();
	}

	internal override IReadOnlyList<UIElement> VisualChildren => _visualChildren;

	protected override Size MeasureOverride(Size available)
	{
		_textBlock.Text = Text;
		_textBlock.FontSize = FontSize;

		// Measure the text unbounded in width so it reports its full single-line extent (the field scrolls to it
		// rather than wrapping or capping at the viewport).
		_textBlock.Measure(new Size(float.PositiveInfinity, available.Height));
		_caretVisual.Measure(available);
		_selectionHighlight.Measure(available);

		var lineHeight = TextFont.LineHeight * FontSize;
		var width = float.IsPositiveInfinity(available.Width) ? _textBlock.DesiredSize.Width + Pad.Horizontal + 2f : available.Width;
		return new Size(width, lineHeight + Pad.Vertical);
	}

	protected override Size ArrangeOverride(Size finalSize)
	{
		var lineHeight = TextFont.LineHeight * FontSize;
		var viewport = MathF.Max(0f, finalSize.Width - Pad.Horizontal);

		// Keep the caret inside the viewport, then pull back so the text's end never floats past the right edge
		// leaving blank space. Everything below arranges in this scrolled content space (clipped to the field).
		var caretX = OffsetOf(_caret);
		if (caretX - _scrollOffset < 0f)
			_scrollOffset = caretX;
		else if (caretX - _scrollOffset > viewport)
			_scrollOffset = caretX - viewport;
		var contentWidth = OffsetOf(Text.Length);
		_scrollOffset = Math.Clamp(_scrollOffset, 0f, MathF.Max(0f, contentWidth - viewport));

		var originX = Pad.Left - _scrollOffset;
		_textBlock.Arrange(new Rect(originX, Pad.Top, MathF.Max(contentWidth, viewport), lineHeight));

		_caretVisual.Visibility = _focused ? Visibility.Visible : Visibility.Collapsed;
		_caretVisual.Arrange(new Rect(originX + caretX, Pad.Top, 1f, lineHeight));

		if (SelectionLength > 0)
		{
			var x0 = originX + OffsetOf(SelectionStart);
			var x1 = originX + OffsetOf(SelectionStart + SelectionLength);
			_selectionHighlight.Visibility = Visibility.Visible;
			_selectionHighlight.Arrange(new Rect(x0, Pad.Top, MathF.Max(0f, x1 - x0), lineHeight));
		}
		else
		{
			_selectionHighlight.Visibility = Visibility.Collapsed;
			_selectionHighlight.Arrange(new Rect(originX, Pad.Top, 0f, lineHeight));
		}
		return finalSize;
	}

	/// <summary>The caret's current blink opacity (test seam).</summary>
	internal float CaretOpacity => _caretVisual.Opacity;

	/// <summary>The horizontal scroll offset in DIPs (test seam).</summary>
	internal float HorizontalScrollOffset => _scrollOffset;

	/// <summary>The caret's arranged rect within the field (test seam).</summary>
	internal Rect CaretRect => _caretVisual.LayoutRect;

	private protected override void OnForegroundChanged(Brush? foreground) => ShowTextForeground();

	// The text is the box's Foreground, or the built-in look's where it is unset, and the disabled text brush while the box
	// is disabled, whatever is set. An image brush can't paint glyphs, so the text draws nothing with one, as inherited
	// text does.
	private void ShowTextForeground() =>
		_textBlock.Foreground = !CanHandleInput ? TemplateStates.DisabledForeground : Foreground is TileBrush ? NoText : Foreground ?? TextForeground;

	private protected override void OnIsEnabledChanged(bool isEnabled)
	{
		ShowTextForeground();
		InvalidateContent();
	}

	// Disabled shows the built-in looks' disabled fill and border over whatever is set, as WinUI's TextBox shows
	// TextControlBackgroundDisabled; a disabled box has no focus, and its hover is not shown.
	private protected override VisualContent? UpdateContent()
	{
		if (!CanHandleInput)
			return RetainedRect(TemplateStates.DisabledBackground.CompositionBrush, 3f, TemplateStates.DisabledBorder.CompositionBrush, 1f);
		var brush = _focused ? FocusBorder : _pointerOver ? HoverBorder : BorderBrush?.CompositionBrush ?? RestBorder;
		var fill = _focused ? FocusBackground : Background?.CompositionBrush ?? RestBackground;
		var thickness = _focused ? 1.5f : 1f;
		return RetainedRect(fill, 3f, brush, thickness);
	}

	// A repeating square-wave on the caret's Opacity: hold solid through the first half-period, ramp off, hold hidden
	// through the second. RepeatBehavior.Forever means it never completes; restarting it (on each edit) makes the
	// caret solid again, so it only blinks once typing goes idle.
	private Storyboard BuildCaretBlink()
	{
		var blink = new DoubleAnimationUsingKeyFrames
		{
			Duration = TimeSpan.FromSeconds(2 * CaretBlinkHalfSeconds),
			RepeatBehavior = RepeatBehavior.Forever,
			Apply = v => _caretVisual.SetAnimatedValue(OpacityProperty, (float)v),
			Release = () => _caretVisual.ClearAnimatedValue(OpacityProperty),
		};
		blink.KeyFrames.Add(new DoubleKeyFrame { KeyTime = TimeSpan.Zero, Value = 1.0 });
		blink.KeyFrames.Add(new DoubleKeyFrame { KeyTime = TimeSpan.FromSeconds(CaretBlinkHalfSeconds - CaretBlinkRampSeconds), Value = 1.0 });
		blink.KeyFrames.Add(new DoubleKeyFrame { KeyTime = TimeSpan.FromSeconds(CaretBlinkHalfSeconds), Value = 0.0 });
		return new Storyboard { Children = { blink } };
	}

	// Begin (or restart) the blink — solid first, then blinking. A no-op until focused and attached to a host clock.
	private void RestartCaretBlink()
	{
		if (_focused && Clock is { } clock)
		{
			clock.Begin(_caretBlink);
			_caretClock = clock;
		}
	}

	// Stopped on the clock it was begun on, which a box that has left its tree (and its root's clock with it) still has.
	private void StopCaretBlink()
	{
		(_caretClock ?? Clock)?.Stop(_caretBlink);
		_caretClock = null;
		_caretVisual.ClearAnimatedValue(OpacityProperty);
	}

	// The clock the caret's blink runs on, while it runs.
	private AnimationClock? _caretClock;

	// The x pixel of the caret/selection edge before character index `i`.
	private float OffsetOf(int index)
	{
		index = Math.Clamp(index, 0, Text.Length);
		return index == 0 ? 0f : TextFont.MeasureWidth(Text.AsSpan(0, index)) * FontSize;
	}

	private void OnTextChanged()
	{
		_caret = Math.Clamp(_caret, 0, Text.Length);
		_anchor = Math.Clamp(_anchor, 0, Text.Length);
		TextChanged?.Invoke(this, EventArgs.Empty);
	}

	private void OnGotFocus(object sender, RoutedEventArgs e)
	{
		_focused = true;
		_caret = _anchor = Text.Length;
		RestartCaretBlink();
		InvalidateContent();
		InvalidateArrange();
	}

	private void OnLostFocus(object sender, RoutedEventArgs e)
	{
		_focused = false;
		StopCaretBlink();
		InvalidateContent();
		InvalidateArrange();
	}

	private void OnPointerEntered(object sender, RoutedEventArgs e)
	{
		_pointerOver = true;
		InvalidateContent();
	}

	private void OnPointerExited(object sender, RoutedEventArgs e)
	{
		_pointerOver = false;
		InvalidateContent();
	}

	private void OnCharacterReceived(object sender, RoutedEventArgs e)
	{
		// Windows sends a control character for Ctrl+Backspace, which comes after the letters
		if (e is not CharacterReceivedRoutedEventArgs c || char.IsControl(c.Character))
			return;
		ReplaceSelection(c.Character.ToString());
		e.Handled = true;
	}

	private void OnKeyDown(object sender, RoutedEventArgs e)
	{
		if (e is not KeyRoutedEventArgs key)
			return;
		var control = (key.Modifiers & ModifierKeys.Control) != 0;
		var shift = (key.Modifiers & ModifierKeys.Shift) != 0;

		switch (key.Key)
		{
			case VirtualKey.Back when control: DeleteWordBefore(); break;
			case VirtualKey.Delete when control: DeleteWordAfter(); break;
			case VirtualKey.Left when control: MoveCaret(WordToTheLeft(shift), shift); break;
			case VirtualKey.Right when control: MoveCaret(WordToTheRight(shift), shift); break;
			case VirtualKey.Back: Backspace(); break;
			case VirtualKey.Delete: DeleteForward(); break;
			case VirtualKey.Left: MoveCaret(_caret - 1, shift); break;
			case VirtualKey.Right: MoveCaret(_caret + 1, shift); break;
			case VirtualKey.Home: MoveCaret(0, shift); break;
			case VirtualKey.End: MoveCaret(Text.Length, shift); break;
			case VirtualKey.A when control: SelectAll(); break;
			case VirtualKey.C when control: Copy(); break;
			case VirtualKey.X when control: Cut(); break;
			case VirtualKey.V when control: ReplaceSelection(_clipboard); break;
			default: return;
		}
		e.Handled = true;
	}

	private void MoveCaret(int position, bool extend)
	{
		_caret = Math.Clamp(position, 0, Text.Length);
		if (!extend)
			_anchor = _caret;
		RestartCaretBlink();
		InvalidateArrange();
	}

	private void Backspace()
	{
		if (SelectionLength > 0)
			DeleteSelection();
		else if (_caret > 0)
			SetTextAndCaret(Text[..(_caret - 1)] + Text[_caret..], _caret - 1);
	}

	private void DeleteForward()
	{
		if (SelectionLength > 0)
			DeleteSelection();
		else if (_caret < Text.Length)
			SetTextAndCaret(Text[.._caret] + Text[(_caret + 1)..], _caret);
	}

	// A selection that isn't extended collapses to the side that the caret goes to, and where a word begins right there, that
	// is as far as it goes.
	private int WordToTheLeft(bool extend)
	{
		var from = extend ? _caret : SelectionStart;
		return !extend && SelectionLength > 0 && WordStops.IsAt(Text, from) ? from : WordStops.Before(Text, from);
	}

	private int WordToTheRight(bool extend)
	{
		var from = extend ? _caret : SelectionStart + SelectionLength;
		return !extend && SelectionLength > 0 && WordStops.IsAt(Text, from) ? from : WordStops.After(Text, from);
	}

	// As in WinUI, these two go from where a selection starts, and not by what is selected. Half a character is never left behind.
	private void DeleteWordBefore()
	{
		var end = WordStops.IsInPair(Text, SelectionStart) ? SelectionStart + 1 : SelectionStart;
		var start = WordStops.Before(Text, end);
		if (start < end)
			SetTextAndCaret(Text.Remove(start, end - start), start);
	}

	private void DeleteWordAfter()
	{
		var start = WordStops.IsInPair(Text, SelectionStart) ? SelectionStart - 1 : SelectionStart;
		var end = WordStops.After(Text, start);
		if (end > start)
			SetTextAndCaret(Text.Remove(start, end - start), start);
	}

	private void Copy()
	{
		if (SelectionLength > 0)
			_clipboard = Text.Substring(SelectionStart, SelectionLength);
	}

	private void Cut()
	{
		if (SelectionLength == 0)
			return;
		_clipboard = Text.Substring(SelectionStart, SelectionLength);
		DeleteSelection();
	}

	private void DeleteSelection()
	{
		var start = SelectionStart;
		SetTextAndCaret(Text[..start] + Text[(start + SelectionLength)..], start);
	}

	private void ReplaceSelection(string insert)
	{
		var start = SelectionStart;
		var end = start + SelectionLength;
		SetTextAndCaret(Text[..start] + insert + Text[end..], start + insert.Length);
	}

	private void SetTextAndCaret(string text, int caret)
	{
		Text = text;                          // raises TextChanged + invalidates measure
		_caret = _anchor = Math.Clamp(caret, 0, Text.Length);
		RestartCaretBlink();
		InvalidateArrange();
	}
}
