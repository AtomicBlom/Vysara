using BinaryVibrance.Vysara.Controls;
using BinaryVibrance.Vysara.Media;

namespace BinaryVibrance.Vysara.Documents;

/// <summary>
/// Paints parts of a text block's text in a colour of their own, as WinUI's <c>TextHighlighter</c>: add one to
/// <see cref="TextBlock.TextHighlighters"/> with the <see cref="Ranges"/> it paints. The text is laid out as it was, so
/// changing a highlighter repaints with no layout and no shaping, and a range stays on its letters while the text around
/// it changes. Where two highlighters, or two ranges, meet over a character the later one paints it.
/// <para>
/// Like a brush, a highlighter can be shared by several text blocks, which WinUI refuses, and is listened to only by those
/// in a live tree. WinUI's <c>Background</c> is not provided: nothing is painted behind the ranges, where WinUI paints a
/// theme brush behind one that sets none.
/// </para>
/// </summary>
public sealed class TextHighlighter : DependencyObject, ISubPropertyListener
{
	/// <summary>The brush the ranges' glyphs are painted with instead of the text's own; a gradient is measured over the
	/// text block's layout box, as its foreground is. Null, the default, leaves them as they are, where WinUI paints them
	/// with a theme brush.</summary>
	public static readonly DependencyProperty<TextHighlighter, Brush?> ForegroundProperty =
		DependencyProperty.Register(nameof(Foreground),
			new PropertyMetadata<TextHighlighter, Brush?>
			{
				Validate = static (_, brush) => InheritedText.ValidateForeground(brush),
				PropertyChanged = static (h, old, @new) => h.OnForegroundChanged(old, @new),
			});

	private readonly TextRangeCollection _ranges;
	private ListenerList _listeners;

	public TextHighlighter() => _ranges = new TextRangeCollection(this);

	/// <summary>The brush the ranges' glyphs are painted with (<see cref="ForegroundProperty"/>).</summary>
	public Brush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

	/// <summary>The parts of the text it paints, in any order. What reaches past the text is ignored.</summary>
	public IList<TextRange> Ranges => _ranges;

	/// <summary>How many uses by live text blocks are registered.</summary>
	internal int ListenerCount => _listeners.Count;

	// It listens to its brush only while something listens to it, so a brush that outlives the text doesn't keep it alive.
	internal void AddListener(ISubPropertyListener listener)
	{
		if (_listeners.Count == 0)
			Foreground?.AddListener(this);
		_listeners.Add(listener);
	}

	internal void RemoveListener(ISubPropertyListener listener)
	{
		var before = _listeners.Count;
		_listeners.Remove(listener);
		if (before > 0 && _listeners.Count == 0)
			Foreground?.RemoveListener(this);
	}

	/// <summary>Tell the text showing this highlighter that what it paints changed.</summary>
	internal void Changed() => _listeners.Notify(this);

	void ISubPropertyListener.OnSubPropertyChanged(object source) => Changed();

	private void OnForegroundChanged(Brush? old, Brush? @new)
	{
		if (_listeners.Count > 0)
		{
			old?.RemoveListener(this);
			@new?.AddListener(this);
		}
		Changed();
	}
}
