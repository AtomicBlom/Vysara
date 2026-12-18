using Foundation;

using UIKit;

namespace BinaryVibrance.Vysara.Gallery.iOS;

/// <summary>
/// Holds the <see cref="GalleryView"/>, with the status bar hidden and the home indicator put away while it isn't used, so
/// the gallery has the whole screen; the shell keeps clear of what the safe area leaves out. While no text field has focus
/// it takes a hardware keyboard's keys, as the view takes them while one has: being no text input, being the first
/// responder brings no keyboard up.
/// </summary>
internal sealed class GalleryViewController(string? page) : UIViewController
{
	private GalleryView? _view;

	public override void LoadView() => View = _view = new GalleryView(page);

	public override bool PrefersStatusBarHidden() => true;

	public override bool PrefersHomeIndicatorAutoHidden => true;

	public override bool CanBecomeFirstResponder => true;

	public override void PressesBegan(NSSet<UIPress> presses, UIPressesEvent evt)
	{
		// The view passes on the presses it had as first responder, which the gallery has already. No text input takes text
		// here, so the keys' own characters are what they type; presses that are no keys of the gallery's go on up the
		// responder chain.
		if (_view is not { IsFirstResponder: false } view || !view.Keys.Began(presses, typeCharacters: true))
			base.PressesBegan(presses, evt);
	}

	// Every press ends here that began here, whoever is first responder by then; one the view had is already let go.
	public override void PressesEnded(NSSet<UIPress> presses, UIPressesEvent evt)
	{
		_view?.Keys.Ended(presses);
		base.PressesEnded(presses, evt);
	}

	public override void PressesCancelled(NSSet<UIPress> presses, UIPressesEvent evt)
	{
		_view?.Keys.Ended(presses);
		base.PressesCancelled(presses, evt);
	}

	/// <summary>Let go of every key held, for the scene losing the user's attention: their ups never come.</summary>
	public void ReleaseKeys() => _view?.Keys.ReleaseAll();
}
