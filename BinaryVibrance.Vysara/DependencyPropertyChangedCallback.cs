namespace BinaryVibrance.Vysara;

/// <summary>Called when a dependency property's value on an object changes, for a callback registered with
/// <see cref="DependencyObject.RegisterPropertyChangedCallback"/>, as in WinUI.</summary>
/// <param name="sender">The object whose value changed.</param>
/// <param name="dp">The property whose value changed.</param>
public delegate void DependencyPropertyChangedCallback(DependencyObject sender, DependencyProperty dp);
