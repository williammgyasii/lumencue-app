using ReactiveUI;

namespace ChurchProjection.UI.ViewModels.Operator;

/// <summary>One meaning in a word card's list; <see cref="IsLive"/> when it is the one on the strip.</summary>
public sealed class MeaningChoice(string text) : ReactiveObject
{
    private bool _isLive;

    public string Text { get; } = text;

    public bool IsLive
    {
        get => _isLive;
        set => this.RaiseAndSetIfChanged(ref _isLive, value);
    }
}
