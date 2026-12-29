namespace Umbraco.AI.Core.Tools;

/// <summary>
/// Tells a caller that <see cref="AIToolBase{TArgs}"/> could not describe a call or resolve its phrase. Both
/// answer null then, which is also the answer for "nothing to say" and "no phrase needed".
/// </summary>
internal sealed class AIToolLookupWatch : IDisposable
{
    private static readonly AsyncLocal<AIToolLookupWatch?> Current = new();

    private readonly AIToolLookupWatch? _outer;

    private AIToolLookupWatch()
    {
        _outer = Current.Value;
        Current.Value = this;
    }

    /// <summary>Why the first lookup that failed did so, or null when none has.</summary>
    public Type? Failure { get; private set; }

    /// <summary>Watches the lookups made from here until disposed.</summary>
    public static AIToolLookupWatch Start() => new();

    /// <summary>Records a failed lookup for whoever is watching. Does nothing when nobody is.</summary>
    public static void Report(Type failure)
    {
        if (Current.Value is { } watch)
        {
            watch.Failure ??= failure;
        }
    }

    public void Dispose() => Current.Value = _outer;
}
