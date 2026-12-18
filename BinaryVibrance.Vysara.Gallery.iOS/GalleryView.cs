using System.Diagnostics;
using System.Numerics;

using BinaryVibrance.Vysara.Input;

using CoreAnimation;

using CoreGraphics;

using Foundation;

using UIKit;

namespace BinaryVibrance.Vysara.Gallery.iOS;

/// <summary>
/// The gallery, drawn by <see cref="GalleryRenderer"/> into a BGRA buffer at the screen's own pixel size and shown as this
/// view's layer image, one pixel to one. A display link composes every frame and rasterizes only when the composed frame
/// changed, as the Win32 host does. Touches become Vysara pointer events in those pixels, and the keyboards' keys and text
/// (GalleryView.Keyboard.cs). The shell keeps clear of the parts of the screen the safe area leaves out (the camera cutout,
/// the rounded corners, the home indicator), and on a phone's narrow screen hides its list of pages.
/// </summary>
internal sealed partial class GalleryView : UIKit.UIView
{
	// The most one frame moves the gallery's time on. The time the app spent off the screen, or a stall, is not a frame's
	// step (Kaldra's iOS host doesn't count it either), so animations carry on from where they were.
	private const double MaxStep = 0.1;

	// Narrower than this, in points, the list of pages leaves a page too little room beside it: a phone held either way up,
	// or an iPad's narrower Split View.
	private const double NarrowWidth = 760;

	// Where a touch the system takes is let go: off the surface, so nothing is under it.
	private static readonly Vector2 Away = new(-1f, -1f);

	private readonly GalleryShell _shell;
	private readonly GalleryRenderer _renderer;
	private readonly Stopwatch _clock = Stopwatch.StartNew();
	private readonly CGColorSpace _srgb = CGColorSpace.CreateSrgb()
		?? throw new InvalidOperationException("Core Graphics has no sRGB colour space.");
	private CADisplayLink? _link;
	private byte[] _bgra = [];
	private int _width;
	private int _height;
	private long _lastKey;
	private bool _drawn;
	private double _lastClock;
	private double _seconds;

	public GalleryView(string? page) : base(CGRect.Empty)
	{
		// No Quit, as an iOS app doesn't quit itself: https://github.com/AtomicBlom/Vysara/issues/126
		_shell = new GalleryShell(page);
		_renderer = new GalleryRenderer(_shell);
		Keys = new GalleryKeys(_renderer);
		BackgroundColor = UIColor.Black;
		MultipleTouchEnabled = false;
		// The image is the view's size in pixels, so nothing is resampled.
		Layer.MagnificationFilter = CALayer.FilterNearest;
		Layer.ContentsGravity = CALayer.GravityResize;
	}

	public override void MovedToWindow()
	{
		base.MovedToWindow();
		if (Window is null)
		{
			_link?.Invalidate();
			_link = null;
			StopObservingKeyboard();
			return;
		}
		ObserveKeyboard();
		if (_link is not null)
			return;
		_link = CADisplayLink.Create(Tick);
		_link.AddToRunLoop(NSRunLoop.Main, NSRunLoopMode.Common);
	}

	private float PixelScale => (float)TraitCollection.DisplayScale;

	private void Tick()
	{
		var clock = _clock.Elapsed.TotalSeconds;
		_seconds += Math.Min(clock - _lastClock, MaxStep);
		_lastClock = clock;

		var scale = PixelScale;
		var width = (int)Math.Round(Bounds.Width * scale);
		var height = (int)Math.Round(Bounds.Height * scale);
		if (width <= 0 || height <= 0)
			return;

		var resized = width != _width || height != _height;
		if (resized)
		{
			_bgra = new byte[width * height * 4];
			(_width, _height) = (width, height);
		}

		_renderer.Scale = scale;
		var insets = SafeAreaInsets;
		_renderer.SafeAreaInsets = new Thickness((float)insets.Left * scale, (float)insets.Top * scale,
			(float)insets.Right * scale, (float)insets.Bottom * scale);
		var narrow = Bounds.Width - insets.Left - insets.Right < NarrowWidth;
		if (narrow != _shell.Narrow)
			_shell.Narrow = narrow;
		_renderer.InputPaneHeight = KeyboardHeight(scale);

		var key = _renderer.Compose(width, height, _seconds);
		UpdateTextInput(_renderer.TakesText);
		if (!resized && _drawn && key == _lastKey)
			return;
		_lastKey = key;
		_renderer.PresentTo(_bgra, forceFull: resized || !_drawn);

		// The layer keeps the image after this returns while the buffer is drawn into again, so the image takes a copy. Its
		// cost on a device: https://github.com/AtomicBlom/Vysara/issues/128
		using var bytes = NSData.FromArray(_bgra);
		using var provider = new CGDataProvider(bytes);
		using var image = new CGImage(width, height, 8, 32, width * 4, _srgb,
			CGBitmapFlags.ByteOrder32Little | CGBitmapFlags.NoneSkipFirst, provider, null, false, CGColorRenderingIntent.Default);
		Layer.Contents = image;

		if (!_drawn)
		{
			_drawn = true;
			// The page it names is the one shown, so a launch asked for a page can be checked against it
			Console.WriteLine($"[vysara] Gallery drew its first frame of the {_shell.Page.Key} page, {width}x{height} at {scale}x");
		}
	}

	public override void TouchesBegan(NSSet touches, UIEvent? evt)
	{
		_touched = _takesText;
		if (Position(touches) is { } at)
		{
			_renderer.QueuePointer(PointerInput.Move(at, device: PointerDeviceType.Touch));
			_renderer.QueuePointer(PointerInput.Press(at, device: PointerDeviceType.Touch));
		}
	}

	public override void TouchesMoved(NSSet touches, UIEvent? evt)
	{
		if (Position(touches) is { } at)
			_renderer.QueuePointer(PointerInput.Move(at, PointerButtons.Left, device: PointerDeviceType.Touch));
	}

	public override void TouchesEnded(NSSet touches, UIEvent? evt)
	{
		if (Position(touches) is { } at)
			_renderer.QueuePointer(PointerInput.Release(at, device: PointerDeviceType.Touch));
	}

	// The system took the touch (an edge swipe, an alert). It is let go off the surface, with no move there first: what it
	// was over sees it leave before the release, so a button it pressed doesn't click and a list item doesn't take it, and a
	// slider it drags stops where it was rather than following it off the edge.
	public override void TouchesCancelled(NSSet touches, UIEvent? evt) =>
		_renderer.QueuePointer(PointerInput.Release(Away, device: PointerDeviceType.Touch));

	// The touch's position in the rendered image's pixels.
	private Vector2? Position(NSSet touches)
	{
		if (touches.AnyObject is not UITouch touch)
			return null;
		var point = touch.LocationInView(this);
		var scale = PixelScale;
		return new Vector2((float)point.X * scale, (float)point.Y * scale);
	}
}
