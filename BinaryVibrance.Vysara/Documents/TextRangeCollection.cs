using System.Collections.ObjectModel;

namespace BinaryVibrance.Vysara.Documents;

/// <summary>The ranges one <see cref="TextHighlighter"/> paints, in any order. Every change repaints the text showing
/// it.</summary>
internal sealed class TextRangeCollection(TextHighlighter owner) : Collection<TextRange>
{
	protected override void InsertItem(int index, TextRange item)
	{
		base.InsertItem(index, item);
		owner.Changed();
	}

	protected override void SetItem(int index, TextRange item)
	{
		if (this[index] == item)
			return;
		base.SetItem(index, item);
		owner.Changed();
	}

	protected override void RemoveItem(int index)
	{
		base.RemoveItem(index);
		owner.Changed();
	}

	protected override void ClearItems()
	{
		if (Count == 0)
			return;
		base.ClearItems();
		owner.Changed();
	}
}
