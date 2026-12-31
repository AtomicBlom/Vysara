using BinaryVibrance.Vysara.Composition;

namespace BinaryVibrance.Vysara.Extensions;

/// <summary>
/// Draws each letter of a <see cref="Controls.TextBlock"/> in a way of its own once the text has been laid out: a line that
/// comes a letter at a time, a wave, a word that jumps, chalk that smears. Derive from it, and set it as
/// <c>vysara:TextEffects.Transformer</c>. WinUI has nothing like it.
/// <para>
/// <see cref="Transform"/> is asked about each glyph as the text is drawn, and says how to draw it: moved, scaled, turned,
/// faded, softened or in another colour, once, several times or not at all. The text is measured, wrapped and shaped as it
/// would be without, stays one draw, and allocates nothing once warm. An outline and a shadow go with their glyph, and a
/// <see cref="Documents.TextHighlighter"/> paints it as before. As the text is being drawn, <see cref="Transform"/> must not
/// change the text block.
/// </para>
/// <para>
/// It has no clock. What it does goes by its own properties, which markup binds and a storyboard animates: a dependency
/// property registered with <see cref="InvalidationFlags.Render"/> repaints the text in place when it changes, and
/// <see cref="Invalidate"/> does so for anything else. Like a brush, a transformer can be shared by several text blocks,
/// and is listened to only by those in a live tree.
/// </para>
/// </summary>
public abstract class TextTransformer : DependencyObject, IGlyphTransformer
{
	private ListenerList _listeners;

	/// <summary>How many uses by live text blocks are registered.</summary>
	internal int ListenerCount => _listeners.Count;

	internal void AddListener(ISubPropertyListener listener) => _listeners.Add(listener);

	internal void RemoveListener(ISubPropertyListener listener) => _listeners.Remove(listener);

	/// <inheritdoc />
	public abstract void Transform(in GlyphPlacement glyph, List<GlyphAppearance> appearances);

	/// <summary>Draw the text again, as something that <see cref="Transform"/> goes by has changed.</summary>
	protected void Invalidate() => _listeners.Notify(this);

	/// <summary>A property registered with <see cref="InvalidationFlags"/> changed: draw the text again, whichever they are,
	/// as a transformer has no layout.</summary>
	protected override void OnPropertyInvalidated(DependencyProperty dp, InvalidationFlags flags) => Invalidate();
}
