using Foundation;

using UIKit;

namespace BinaryVibrance.Vysara.Gallery.iOS;

/// <summary>The application delegate, which only says that the gallery's scenes are <see cref="GallerySceneDelegate"/>'s.</summary>
[Register("GalleryAppDelegate")]
internal sealed class GalleryAppDelegate : UIApplicationDelegate
{
	public override bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions) => true;

	public override UISceneConfiguration GetConfiguration(UIApplication application, UISceneSession connectingSceneSession, UISceneConnectionOptions options) =>
		new("Gallery", connectingSceneSession.Role) { DelegateType = typeof(GallerySceneDelegate) };
}
