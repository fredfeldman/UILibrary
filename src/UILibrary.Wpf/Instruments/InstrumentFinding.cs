using UILibrary.Wpf.Controls;

namespace UILibrary.Wpf.Instruments;

/// <summary>Something that an instrument noticed in its values, in words for the user.</summary>
public sealed record InstrumentFinding(Tone Tone, string Text);
