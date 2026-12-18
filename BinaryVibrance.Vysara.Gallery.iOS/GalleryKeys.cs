using System.Globalization;
using System.Text;

using BinaryVibrance.Vysara.Input;

using Foundation;

using UIKit;

namespace BinaryVibrance.Vysara.Gallery.iOS;

/// <summary>
/// A hardware keyboard's keys, and what the keyboards type, sent to the gallery as the Win32 host sends a window's: each key
/// down when pressed and up when let go, and the characters typed as text.
/// </summary>
/// <remarks>
/// UIKit sends a press to the first responder: the <see cref="GalleryView"/> while a text field has focus, which brings the
/// on-screen keyboard up, and its controller otherwise. While the view takes text, UIKit's text system types what the keys
/// type through it (<see cref="Type"/>, <see cref="DeleteBackward"/>), so its presses send no characters of their own. The
/// on-screen keyboard's Return and delete arrive that way too, and are sent as the keys they are, unless a hardware
/// keyboard holds that key, whose press has sent it already.
/// </remarks>
internal sealed class GalleryKeys(GalleryRenderer renderer)
{
	// The keys sent down and not yet up, by VirtualKey, every one of which is below 256.
	private readonly bool[] _held = new bool[256];

	/// <summary>
	/// Send the keys in <paramref name="presses"/> down, and with <paramref name="typeCharacters"/> what they type: for when
	/// no text input takes it, the text system typing it otherwise. Returns whether any press was a key the gallery knows.
	/// </summary>
	public bool Began(NSSet<UIPress> presses, bool typeCharacters)
	{
		var known = false;
		foreach (var press in presses)
		{
			if (press.Key is not { } uiKey)
				continue;
			var key = ToKey(uiKey.KeyCode);
			var modifiers = ToModifiers(uiKey.ModifierFlags);
			if (key != VirtualKey.None)
			{
				known = true;
				_held[(int)key] = true;
				// UIKit sends a held key once, with no repeats: https://github.com/AtomicBlom/Vysara/issues/127
				renderer.QueueKey(new KeyInput(key, Down: true, Repeat: false, modifiers, Micros(press.Timestamp)));
			}
			// Command and Control make a key a shortcut, which types nothing, as on the desktop.
			if (typeCharacters && Types(key) && (modifiers & (ModifierKeys.Control | ModifierKeys.Windows)) == 0)
				QueueText(uiKey.Characters);
		}
		return known;
	}

	/// <summary>Send the keys in <paramref name="presses"/> up: let go, or taken by the system.</summary>
	public void Ended(NSSet<UIPress> presses)
	{
		foreach (var press in presses)
		{
			if (press.Key is not { } uiKey)
				continue;
			var key = ToKey(uiKey.KeyCode);
			if (key == VirtualKey.None || !_held[(int)key])
				continue;
			_held[(int)key] = false;
			renderer.QueueKey(new KeyInput(key, Down: false, Repeat: false, ToModifiers(uiKey.ModifierFlags), Micros(press.Timestamp)));
		}
	}

	/// <summary>Let go of every key held, for the app losing the user's attention, after which their ups never come.</summary>
	public void ReleaseAll()
	{
		for (var i = 0; i < _held.Length; i++)
		{
			if (!_held[i])
				continue;
			_held[i] = false;
			renderer.QueueKey(new KeyInput((VirtualKey)i, Down: false, Repeat: false, ModifierKeys.None, Now()));
		}
	}

	/// <summary>What a keyboard typed into the view: characters as text, and a new line or a tab as Return or Tab.</summary>
	public void Type(string text)
	{
		var start = 0;
		for (var i = 0; i < text.Length; i++)
		{
			var key = text[i] switch
			{
				'\n' or '\r' => VirtualKey.Enter,
				'\t' => VirtualKey.Tab,
				_ => VirtualKey.None,
			};
			if (key == VirtualKey.None)
				continue;
			if (i > start)
				renderer.QueueText(text.AsSpan(start, i - start));
			Tap(key);
			start = i + 1;
		}
		if (start < text.Length)
			renderer.QueueText(text.AsSpan(start));
	}

	/// <summary>The keyboard's delete key, as Backspace.</summary>
	public void DeleteBackward() => Tap(VirtualKey.Back);

	// A key the text system typed, pressed and let go at once, unless a hardware keyboard holds it: that press sent it. If the
	// text system repeats a held key, this drops the repeats: https://github.com/AtomicBlom/Vysara/issues/127
	private void Tap(VirtualKey key)
	{
		if (_held[(int)key])
			return;
		var now = Now();
		renderer.QueueKey(new KeyInput(key, Down: true, Repeat: false, ModifierKeys.None, now));
		renderer.QueueKey(new KeyInput(key, Down: false, Repeat: false, ModifierKeys.None, now));
	}

	// A press's characters, less the control characters (Return, Tab, Escape: keys) and the private-use ones Apple names
	// function keys with.
	private void QueueText(string characters)
	{
		Span<char> chars = stackalloc char[2];
		foreach (var rune in characters.EnumerateRunes())
		{
			if (Rune.IsControl(rune) || Rune.GetUnicodeCategory(rune) == UnicodeCategory.PrivateUse)
				continue;
			renderer.QueueText(chars[..rune.EncodeToUtf16(chars)]);
		}
	}

	// Whether what the key produces is text: a letter, digit or space, or a key Vysara has no name for (punctuation, the
	// keypad, a national layout's own). Return, Tab, the arrows and the like are keys alone.
	private static bool Types(VirtualKey key) => key is VirtualKey.None or VirtualKey.Space
		or >= VirtualKey.Number0 and <= VirtualKey.Number9
		or >= VirtualKey.A and <= VirtualKey.Z;

	/// <summary>The key a hardware keyboard's HID usage names, or <see cref="VirtualKey.None"/> for one Vysara has no name
	/// for. Usages name physical keys; what they type comes separately.</summary>
	private static VirtualKey ToKey(UIKeyboardHidUsage usage) => usage switch
	{
		>= UIKeyboardHidUsage.KeyboardA and <= UIKeyboardHidUsage.KeyboardZ => VirtualKey.A + (int)(usage - UIKeyboardHidUsage.KeyboardA),
		// The number row runs 1 to 9, then 0.
		>= UIKeyboardHidUsage.Keyboard1 and <= UIKeyboardHidUsage.Keyboard9 => VirtualKey.Number1 + (int)(usage - UIKeyboardHidUsage.Keyboard1),
		UIKeyboardHidUsage.Keyboard0 => VirtualKey.Number0,
		>= UIKeyboardHidUsage.KeyboardF1 and <= UIKeyboardHidUsage.KeyboardF12 => VirtualKey.F1 + (int)(usage - UIKeyboardHidUsage.KeyboardF1),

		UIKeyboardHidUsage.KeyboardSpacebar => VirtualKey.Space,
		UIKeyboardHidUsage.KeyboardReturnOrEnter or UIKeyboardHidUsage.KeypadEnter => VirtualKey.Enter,
		UIKeyboardHidUsage.KeyboardEscape => VirtualKey.Escape,
		UIKeyboardHidUsage.KeyboardTab => VirtualKey.Tab,
		UIKeyboardHidUsage.KeyboardDeleteOrBackspace => VirtualKey.Back,
		UIKeyboardHidUsage.KeyboardDeleteForward => VirtualKey.Delete,
		UIKeyboardHidUsage.KeyboardHome => VirtualKey.Home,
		UIKeyboardHidUsage.KeyboardEnd => VirtualKey.End,
		UIKeyboardHidUsage.KeyboardPageUp => VirtualKey.PageUp,
		UIKeyboardHidUsage.KeyboardPageDown => VirtualKey.PageDown,

		UIKeyboardHidUsage.KeyboardLeftArrow => VirtualKey.Left,
		UIKeyboardHidUsage.KeyboardRightArrow => VirtualKey.Right,
		UIKeyboardHidUsage.KeyboardUpArrow => VirtualKey.Up,
		UIKeyboardHidUsage.KeyboardDownArrow => VirtualKey.Down,

		UIKeyboardHidUsage.KeyboardLeftShift or UIKeyboardHidUsage.KeyboardRightShift => VirtualKey.Shift,
		UIKeyboardHidUsage.KeyboardLeftControl or UIKeyboardHidUsage.KeyboardRightControl => VirtualKey.Control,
		UIKeyboardHidUsage.KeyboardLeftAlt or UIKeyboardHidUsage.KeyboardRightAlt => VirtualKey.Alt, // Option

		_ => VirtualKey.None,
	};

	// Command is the Windows key's counterpart, as Kaldra's iOS host takes it (Super), and not Control, so the two stay apart.
	// Command for Vysara's shortcuts on an Apple keyboard: https://github.com/AtomicBlom/Vysara/issues/125
	private static ModifierKeys ToModifiers(UIKeyModifierFlags flags) =>
		((flags & UIKeyModifierFlags.Shift) != 0 ? ModifierKeys.Shift : ModifierKeys.None)
		| ((flags & UIKeyModifierFlags.Control) != 0 ? ModifierKeys.Control : ModifierKeys.None)
		| ((flags & UIKeyModifierFlags.Alternate) != 0 ? ModifierKeys.Alt : ModifierKeys.None)
		| ((flags & UIKeyModifierFlags.Command) != 0 ? ModifierKeys.Windows : ModifierKeys.None);

	// UIKit stamps presses in seconds since the device started.
	private static ulong Micros(double seconds) => (ulong)(seconds * 1_000_000);

	private static ulong Now() => Micros(NSProcessInfo.ProcessInfo.SystemUptime);
}
