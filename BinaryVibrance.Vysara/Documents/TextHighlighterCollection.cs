using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using BinaryVibrance.Vysara.Composition;
using BinaryVibrance.Vysara.Controls;

namespace BinaryVibrance.Vysara.Documents;

/// <summary>
/// The highlighters of one text block, the later ones over the earlier. The text block listens to each while it is in a
/// live tree, and repaints with no layout when one is added, removed or changed.
/// </summary>
internal sealed class TextHighlighterCollection(TextBlock owner) : Collection<TextHighlighter>
{
	// What they come to, kept so that working it out again allocates nothing
	private readonly List<GlyphHighlight> _spans = [];

	/// <summary>Start or stop listening to them all, as the text block joins or leaves a live tree.</summary>
	public void Listen(bool listen)
	{
		for (var i = 0; i < Count; i++)
			Listen(this[i], listen);
	}

	/// <summary>The parts of a text of <paramref name="length"/> characters that they paint, in order and apart: where two
	/// meet, the later one's.</summary>
	public ReadOnlySpan<GlyphHighlight> Resolve(int length)
	{
		_spans.Clear();
		for (var i = 0; i < Count; i++)
		{
			if (this[i].Foreground?.CompositionBrush is not { } brush)
				continue;
			var ranges = this[i].Ranges;
			for (var r = 0; r < ranges.Count; r++)
			{
				var range = ranges[r];
				var start = Math.Max(range.StartIndex, 0);
				var end = (int)Math.Clamp((long)range.StartIndex + range.Length, 0, length);
				if (start < end)
					Cover(new GlyphHighlight(start, end, brush));
			}
		}
		return CollectionsMarshal.AsSpan(_spans);
	}

	protected override void InsertItem(int index, TextHighlighter item)
	{
		ArgumentNullException.ThrowIfNull(item);
		base.InsertItem(index, item);
		OnChanged(null, item);
	}

	protected override void SetItem(int index, TextHighlighter item)
	{
		ArgumentNullException.ThrowIfNull(item);
		var old = this[index];
		base.SetItem(index, item);
		OnChanged(old, item);
	}

	protected override void RemoveItem(int index)
	{
		var old = this[index];
		base.RemoveItem(index);
		OnChanged(old, null);
	}

	protected override void ClearItems()
	{
		if (owner.AttachedRoot is not null)
			Listen(false);
		base.ClearItems();
		owner.OnHighlightersChanged();
	}

	private void OnChanged(TextHighlighter? old, TextHighlighter? @new)
	{
		if (owner.AttachedRoot is not null)
		{
			Listen(old, false);
			Listen(@new, true);
		}
		owner.OnHighlightersChanged();
	}

	private void Listen(TextHighlighter? highlighter, bool listen)
	{
		if (listen)
			highlighter?.AddListener(owner);
		else
			highlighter?.RemoveListener(owner);
	}

	// Lay one span over those there are, cutting back or taking out what it covers.
	private void Cover(GlyphHighlight span)
	{
		var at = 0;
		while (at < _spans.Count && _spans[at].End <= span.Start)
			at++;
		if (at < _spans.Count && _spans[at] is var cut && cut.Start < span.Start)
		{
			_spans[at++] = cut with { End = span.Start };
			if (cut.End > span.End)
				_spans.Insert(at, cut with { Start = span.End });
		}
		while (at < _spans.Count && _spans[at].End <= span.End)
			_spans.RemoveAt(at);
		if (at < _spans.Count && _spans[at].Start < span.End)
			_spans[at] = _spans[at] with { Start = span.End };
		_spans.Insert(at, span);
	}
}
