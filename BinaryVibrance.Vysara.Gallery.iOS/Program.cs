using BinaryVibrance.Vysara.Gallery;
using BinaryVibrance.Vysara.Gallery.iOS;

using Foundation;

using UIKit;

// The page the gallery opens at, by its key (text, controls, ...), as the Win32 host takes it:
//   xcrun simctl launch <device> com.atomicblom.vysara.gallery --page <key>
// The launch arguments come from the process itself: Main's args are empty for an app UIKit starts.
var launch = NSProcessInfo.ProcessInfo.Arguments.Skip(1).ToArray();
Console.WriteLine($"[vysara] Launched with: {string.Join(" ", launch)}");
var at = Array.IndexOf(launch, "--page");
if (at >= 0 && at + 1 < launch.Length)
{
	try
	{
		GalleryLaunch.Page = GalleryPages.Find(launch[at + 1]).Key;
	}
	catch (ArgumentException e)
	{
		Console.Error.WriteLine($"[vysara] {e.Message}");
	}
}
Console.WriteLine($"[vysara] Gallery pages: {string.Join(" ", GalleryPages.All.Select(static p => p.Key))}");

// UIKit takes the process from here, making the app delegate and, through it, the scene the gallery draws in.
UIApplication.Main(args, null, typeof(GalleryAppDelegate));
