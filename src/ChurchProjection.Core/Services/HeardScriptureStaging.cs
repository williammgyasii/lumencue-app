namespace ChurchProjection.Core.Services;

/// <summary>
/// Whether a heard suggestion may move the operator's Scripture tab. Only a chapter and verse the
/// preacher actually named does; guesses (a book name alone, words that sound like a verse) wait in
/// the suggestions list for the operator.
/// </summary>
public static class HeardScriptureStaging
{
    public static bool ShouldStage(string matchType) => matchType == "scripture_reference";
}
