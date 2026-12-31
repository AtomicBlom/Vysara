# Vysara

A retained-mode, WinUI-inspired UI framework for .NET 11, designed for NativeAOT compatibility and headless testability.

## Features

- **Retained-mode control tree** — `UIElement` / `FrameworkElement` / `Control` hierarchy with dependency properties, routed events, and data binding
- **XAML source generator** — `BinaryVibrance.Vysara.SourceGen` compiles `.xaml` files at build time (bundled in the NuGet package) into typed construction code, converting values and resolving types, bindings and property paths at compile time. It accepts a published WinUI-dialect subset (Planning.md §4), implicit styles included (a `Style` with a `TargetType` and no `x:Key` styles every element of exactly that type under its resources); Vysara-only types and attached properties live in the `vysara:` extension namespace (`https://github.com/AtomicBlom/Vysara/extensions`)
- **Brushes and transforms, as WinUI's** — `SolidColorBrush`, `LinearGradientBrush` and `ImageBrush` for `Background` / `BorderBrush` / `Foreground`, shareable from a `ResourceDictionary` and animatable through paths such as `(Border.Background).(SolidColorBrush.Color)`; the `RenderTransform` family (`Translate`, `Scale`, `Rotate`, `Skew`, `Composite`, `Matrix`, `TransformGroup`) and WinUI 3's `UIElement.Translation`. Gradients are drawn exactly, colours above paper white included, with no ramp texture
- **Images, as WinUI's** — `BitmapSource` (decoded with StbImageSharp) and `WriteableBitmap` (rewritten through `PixelBuffer` and `Invalidate()`, every frame if need be, without allocating), plus Vysara's `HostImageSource` for a texture the host supplies, such as a render target. Each image declares straight or premultiplied alpha and sRGB or linear colour, so translucent images blend correctly in linear light, and the host is told when nothing draws an image any more, or it is disposed, so it can release the texture
- **Layout rounding** — `UIRoot.UseLayoutRounding`, as WinUI's `UseLayoutRounding`: every element's edges on whole pixels of its surface at the root's `LayoutScale`, so a thin line covers whole pixels wherever it moves; off by default, so a surface's layout is unchanged unless it asks
- **Compositor** — walks the visual tree and produces a backend-neutral `DrawListData` (vertices + commands) with incremental damage tracking
- **Vector geometry** — WinUI's `Geometry` family (with `Geometry.Transform`) and path markup, and a public tessellator that turns paths into analytically antialiased triangles (WinUI's joins, caps, dashes and fill rules), drawn by the `Vector` primitive from retained shape content (`ShapeContent`: a fill and a stroke painted by colour, exact gradient or image, its tessellation cached) and trimmed at draw time without re-tessellating
- **Shapes, as WinUI's** — `Rectangle`, `Ellipse`, `Line`, `Polyline`, `Polygon` and `Path` with the full stroke set (dashes, joins, miter limit, caps) and `Stretch` layout, hit-tested on what they draw, and animatable without layout or re-tessellation; drawn on with `vysara:StrokeTrim` and coloured along their length with `vysara:StrokeBrushMapping`
- **MTSDF text** — glyph atlases baked by a native, dependency-free generator (`BinaryVibrance.Vysara.Text`, the `vysara-msdf` tool) whose field is checked against each glyph's exact fill and against small text drawn at every sub-pixel phase, a default atlas covering Latin-1 and the common UI symbols, its distance range leaving room for the outlines and soft shadows `vysara:TextEffects` draws from the field, sized in EM and animatable without layout or allocation; shaped behind the swappable `ITextShaper` (advance-based by default, HarfBuzz as a satellite) with OpenType features, so WinUI's `Typography.NumeralAlignment="Tabular"` lines numbers up; `FontSize`, `FontFamily`, `FontWeight` and `Foreground` inherited down the tree from the control or presenter above, as WinUI's are, and each line placed by WinUI's `TextAlignment`, and ranges of a text painted in a colour of their own by WinUI's `TextHighlighter`; each letter moved, turned, faded, softened or drawn several times after layout by an application's own `vysara:TextTransformer`, in the same one draw; a `FontFamily` is a name the host's `UIHost.Fonts` gives an atlas for each weight it has (text takes its weight's, or the nearest, as CSS chooses), so a name can stand for a role whose font changes while the app runs (a theme's), and text with no family, or one the host doesn't hold, draws in its root's `Font`; a shaped run is cached on its content, so recompositing never re-shapes
- **Headless by design** — no GPU dependency; the full layout + input + composite pipeline is unit-testable without a window
- **Animation** — storyboard-based animations driven by `AnimationClock`, targeting WinUI property paths such as `(Canvas.Left)`, with keyframes, WinUI's easing functions, and `ObjectAnimationUsingKeyFrames` to set any property (collapse what a state fades out, show a brush or text); allocation-free code-first `AnimationClock.Tween`; `VisualStateManager` for control state transitions
- **NativeAOT safe** — no reflection at runtime; all code paths are trim-friendly

## Usage

```xml
<PackageReference Include="BinaryVibrance.Vysara" Version="0.1.0-preview.1" />
```

XAML files are automatically picked up as `AdditionalFiles` by the bundled `BinaryVibrance.Vysara.SourceGen` source generator — no extra configuration needed.

## The gallery

`BinaryVibrance.Vysara.Gallery` shows Vysara's features a page each, drawn by the CPU rasterizer into a Win32 window with no GPU:

```
dotnet run --project BinaryVibrance.Vysara.Gallery -c Release                          # the window, at its first page
dotnet run --project BinaryVibrance.Vysara.Gallery -c Release -- --page controls       # the window, at a page
dotnet run --project BinaryVibrance.Vysara.Gallery -c Release -- --capture-pages out   # every page as a PNG, as the tests draw it
dotnet run --project BinaryVibrance.Vysara.Gallery -c Release -- --capture shell.png --page layout
```

The pages live in `BinaryVibrance.Vysara.Gallery.Pages`, one XAML file each, and reload under `dotnet watch run`. `BinaryVibrance.Vysara.Tests` draws each
page and the shell and compares them with their golden images in `BinaryVibrance.Vysara.Tests/Goldens/Gallery/`; after changing a page
on purpose, write its golden again with `VYSARA_GOLDEN_UPDATE=1 dotnet run --project BinaryVibrance.Vysara.Tests -c Release` and look at
the new image before committing it.

`BinaryVibrance.Vysara.Gallery.iOS` shows the same gallery on an iPhone or iPad: the same rasterizer draws it, a UIKit view shows
the pixels, and touches and the keyboards drive it: a hardware keyboard's keys, and the on-screen keyboard while a text field has
focus, the page stopping above it. The shell keeps clear of the camera cutout, the rounded corners and the home indicator, and
on a phone's narrow screen hides its list of pages (the View menu still lists them) and pans a page across. It builds on a Mac
with Xcode and the `ios` workload, and stays out of `BinaryVibrance.Vysara.slnx` so the Windows build never needs them. The page
option goes after the bundle id:

```
dotnet build BinaryVibrance.Vysara.Gallery.iOS -c Release -r iossimulator-arm64
xcrun simctl install booted BinaryVibrance.Vysara.Gallery.iOS/bin/Release/net11.0-ios/iossimulator-arm64/BinaryVibrance.Vysara.Gallery.iOS.app
xcrun simctl launch booted com.atomicblom.vysara.gallery --page controls
```

The iOS workflow (`.github/workflows/ios.yml`), run on a release-candidate tag (`rc/…`) or by hand, opens every page
in an iPad simulator and an iPhone simulator and keeps a picture of each. It also builds an unsigned `.ipa` for a
device, which whoever installs it signs with their own Apple account (Sideloadly, AltStore). The phone's layout is also
a golden on Windows (`shell-phone`), drawn as the iOS host lays it out.

## Integration with Kaldra

Use `BinaryVibrance.Kaldra.UI.Vysara` (from the [Kaldra](https://github.com/AtomicBlom/Kaldra) package) to render Vysara draw lists through the Kaldra render graph.

## Links

- [GitHub](https://github.com/AtomicBlom/Vysara)
