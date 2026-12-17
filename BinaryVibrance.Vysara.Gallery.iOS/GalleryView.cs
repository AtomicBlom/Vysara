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
/// changed, as the Win32 host does. Touches become Vysara pointer events in those pixels.
/// </summary>
internal sealed class GalleryView : UIKit.UIView
{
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

	public GalleryView(string? page) : base(CGRect.Empty)
	{
		_renderer = new GalleryRenderer(new GalleryShell(page));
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
			return;
		}
		if (_link is not null)
			return;
		_link = CADisplayLink.Create(Tick);
		_link.AddToRunLoop(NSRunLoop.Main, NSRunLoopMode.Common);
	}

	private float PixelScale => (float)TraitCollection.DisplayScale;

	private void Tick()
	{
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
		var key = _renderer.Compose(width, height, _clock.Elapsed.TotalSeconds);
		if (!resized && _drawn && key == _lastKey)
			return;
		_lastKey = key;
		_renderer.PresentTo(_bgra, forceFull: resized || !_drawn);

		// The layer keeps the image after this returns while the buffer is drawn into again, so the image takes a copy.
		using var bytes = NSData.FromArray(_bgra);
		using var provider = new CGDataProvider(bytes);
		using var image = new CGImage(width, height, 8, 32, width * 4, _srgb,
			CGBitmapFlags.ByteOrder32Little | CGBitmapFlags.NoneSkipFirst, provider, null, false, CGColorRenderingIntent.Default);
		Layer.Contents = image;

		if (!_drawn)
		{
			_drawn = true;
			Console.WriteLine($"[vysara] Gallery drew its first frame, {width}x{height} at {scale}x");
		}
	}

	public override void TouchesBegan(NSSet touches, UIEvent? evt)
	{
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

	public override void TouchesCancelled(NSSet touches, UIEvent? evt) => TouchesEnded(touches, evt);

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
