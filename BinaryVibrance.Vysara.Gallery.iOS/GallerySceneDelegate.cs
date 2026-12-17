using Foundation;

using UIKit;

namespace BinaryVibrance.Vysara.Gallery.iOS;

/// <summary>The gallery's one scene: a window filled by a <see cref="GalleryView"/>.</summary>
[Register("GallerySceneDelegate")]
internal sealed class GallerySceneDelegate : UIResponder, IUIWindowSceneDelegate
{
	[Export("window")]
	public UIWindow? Window { get; set; }

	[Export("scene:willConnectToSession:options:")]
	public void WillConnect(UIScene scene, UISceneSession session, UISceneConnectionOptions connectionOptions)
	{
		if (scene is not UIWindowScene windowScene)
			return;
		var controller = new UIViewController { View = new GalleryView(GalleryLaunch.Page) };
		Window = new UIWindow(windowScene) { RootViewController = controller };
		Window.MakeKeyAndVisible();
	}
}
