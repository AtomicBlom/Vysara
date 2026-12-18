using CoreGraphics;

using Foundation;

using ObjCRuntime;

using UIKit;

namespace BinaryVibrance.Vysara.Gallery.iOS;

// The keyboards. While a text field has focus the view is the first responder, which brings the on-screen keyboard up, and
// takes what it types (UIKeyInput). The keyboard covers the bottom of the view, which keeps its size, and the shell's page
// stops above it (GalleryRenderer.InputPaneHeight). A hardware keyboard's keys come to the view as presses while it is the
// first responder, and to its controller otherwise. The view takes committed characters, as Vysara's text input does; an
// input method's marked text (UITextInput): https://github.com/AtomicBlom/Vysara/issues/129
internal sealed partial class GalleryView : IUIKeyInput
{
	// Whether a text field has focus: only then may the view be the first responder, so nothing else brings the keyboard up.
	private bool _takesText;

	// Whether a touch began since the last frame, which brings the keyboard back if the user put it away while a text field
	// still has focus.
	private bool _touched;

	// Where the keyboard last said it was going, in the coordinates of the screen it is on (null for the window's own).
	private NSObject? _keyboardObserver;
	private CGRect _keyboardFrame;
	private UIScreen? _keyboardScreen;

	/// <summary>The gallery's keys, which the controller sends a hardware keyboard's presses to while the view is not the
	/// first responder.</summary>
	public GalleryKeys Keys { get; }

	public override bool CanBecomeFirstResponder => _takesText;

	// The field's text is laid out and edited by the gallery, which UIKit can't see, so nothing it would correct or complete.
	[Export("autocapitalizationType")]
	public UITextAutocapitalizationType AutocapitalizationType { get; set; } = UITextAutocapitalizationType.None;

	[Export("autocorrectionType")]
	public UITextAutocorrectionType AutocorrectionType { get; set; } = UITextAutocorrectionType.No;

	[Export("spellCheckingType")]
	public UITextSpellCheckingType SpellCheckingType { get; set; } = UITextSpellCheckingType.No;

	[Export("smartQuotesType", ArgumentSemantic.Assign)]
	public UITextSmartQuotesType SmartQuotesType { get; set; } = UITextSmartQuotesType.No;

	[Export("smartDashesType", ArgumentSemantic.Assign)]
	public UITextSmartDashesType SmartDashesType { get; set; } = UITextSmartDashesType.No;

	[Export("smartInsertDeleteType", ArgumentSemantic.Assign)]
	public UITextSmartInsertDeleteType SmartInsertDeleteType { get; set; } = UITextSmartInsertDeleteType.No;

	// The field may well hold text the keyboard can't see, so its delete key always has something to delete.
	[Export("hasText")]
	public bool HasText => true;

	[Export("insertText:")]
	public void InsertText(string text) => Keys.Type(text ?? "");

	[Export("deleteBackward")]
	public void DeleteBackward() => Keys.DeleteBackward();

	// A hardware keyboard's keys go to the gallery first, then on to the text system, which types what they type through
	// InsertText: their characters are not sent from here, or the field would have them twice.
	public override void PressesBegan(NSSet<UIPress> presses, UIPressesEvent evt)
	{
		Keys.Began(presses, typeCharacters: false);
		base.PressesBegan(presses, evt);
	}

	public override void PressesEnded(NSSet<UIPress> presses, UIPressesEvent evt)
	{
		Keys.Ended(presses);
		base.PressesEnded(presses, evt);
	}

	public override void PressesCancelled(NSSet<UIPress> presses, UIPressesEvent evt)
	{
		Keys.Ended(presses);
		base.PressesCancelled(presses, evt);
	}

	// After each frame: bring the keyboard up when a text field takes focus, put it away when none has it, and bring it back
	// on a touch if the user put it away while one still has it. Then someone takes a hardware keyboard's keys: this view while
	// it takes text, its controller otherwise.
	private void UpdateTextInput(bool wants)
	{
		var touched = _touched;
		_touched = false;
		if (wants && (!_takesText || (touched && !IsFirstResponder)))
		{
			_takesText = true;
			BecomeFirstResponder();
		}
		else if (!wants && _takesText)
		{
			_takesText = false;
			ResignFirstResponder();
		}
		if (!IsFirstResponder && NextResponder is { IsFirstResponder: false } controller)
			controller.BecomeFirstResponder();
	}

	private void ObserveKeyboard() =>
		// Every change in the keyboard's frame comes with the frame it ends at: coming up, going (off the screen), resized,
		// floating on an iPad (empty), or a hardware keyboard's shortcut bar in its place.
		_keyboardObserver ??= UIKeyboard.Notifications.ObserveWillChangeFrame((_, e) =>
		{
			_keyboardFrame = e.FrameEnd;
			// From iOS 16.1 the notification comes from the screen the keyboard is on, whose coordinates its frame is in.
			_keyboardScreen = e.Notification.Object as UIScreen;
		});

	private void StopObservingKeyboard()
	{
		_keyboardObserver?.Dispose(); // the token stops its observer when disposed
		_keyboardObserver = null;
	}

	// How much of the bottom of the view the keyboard covers, in pixels. Its frame is clipped to the view, so a window that
	// only partly reaches down to it (an iPad's Stage Manager, Split View) hears only what it covers; and only a keyboard
	// along the bottom edge counts, so one floating over the middle of an iPad covers nothing the page should stop above.
	private float KeyboardHeight(float scale)
	{
		if (Window is not { } window || _keyboardFrame.Width <= 0 || _keyboardFrame.Height <= 0)
			return 0f;
		var screen = _keyboardScreen ?? window.WindowScene?.Screen;
		var frame = screen is null
			? ConvertRectFromView(_keyboardFrame, null)
			: ConvertRectFromCoordinateSpace(_keyboardFrame, screen.CoordinateSpace);
		var bounds = Bounds;
		var top = Math.Max((double)bounds.Top, (double)frame.Top);
		var bottom = Math.Min((double)bounds.Bottom, (double)frame.Bottom);
		var overlaps = Math.Max((double)bounds.Left, (double)frame.Left) < Math.Min((double)bounds.Right, (double)frame.Right)
			&& top < bottom;
		return overlaps && bottom >= (double)bounds.Bottom - 0.5 ? (float)(((double)bounds.Bottom - top) * scale) : 0f;
	}
}
