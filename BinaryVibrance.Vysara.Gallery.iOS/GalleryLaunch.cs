namespace BinaryVibrance.Vysara.Gallery.iOS;

/// <summary>What the command line asked of the gallery, for the scene: UIKit makes the delegates itself, so nothing can be
/// handed to them.</summary>
internal static class GalleryLaunch
{
	/// <summary>The key of the page to open at, or null for the shell's first.</summary>
	public static string? Page { get; set; }
}
