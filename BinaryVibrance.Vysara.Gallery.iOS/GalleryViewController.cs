using UIKit;

namespace BinaryVibrance.Vysara.Gallery.iOS;

/// <summary>Holds the <see cref="GalleryView"/>, with the status bar hidden: the shell's own menu bar runs along the top
/// edge, where the status bar would draw over it.</summary>
internal sealed class GalleryViewController(string? page) : UIViewController
{
	public override void LoadView() => View = new GalleryView(page);

	public override bool PrefersStatusBarHidden() => true;

	public override bool PrefersHomeIndicatorAutoHidden => true;
}
