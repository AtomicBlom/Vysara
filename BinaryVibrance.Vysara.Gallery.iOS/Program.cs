using BinaryVibrance.Vysara.Gallery;
using BinaryVibrance.Vysara.Gallery.iOS;

using UIKit;

// The page the gallery opens at, by its key (text, controls, ...), as the Win32 host takes it:
//   xcrun simctl launch <device> com.atomicblom.vysara.gallery --page <key>
var at = Array.IndexOf(args, "--page");
if (at >= 0 && at + 1 < args.Length)
{
	try
	{
		GalleryLaunch.Page = GalleryPages.Find(args[at + 1]).Key;
	}
	catch (ArgumentException e)
	{
		Console.Error.WriteLine($"[vysara] {e.Message}");
	}
}
Console.WriteLine($"[vysara] Gallery pages: {string.Join(" ", GalleryPages.All.Select(static p => p.Key))}");

// UIKit takes the process from here, making the app delegate and, through it, the scene the gallery draws in.
UIApplication.Main(args, null, typeof(GalleryAppDelegate));
