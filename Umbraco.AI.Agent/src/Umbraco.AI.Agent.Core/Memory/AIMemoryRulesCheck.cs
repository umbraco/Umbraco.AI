using System.Text.RegularExpressions;

namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// The fixed save rules: secrets are refused, and text that may come from outside content is held.
/// Free to run, and first in the collection.
/// </summary>
public sealed partial class AIMemoryRulesCheck : IAIMemorySaveCheck
{
    // The shortest shared run that counts as copying.
    private const int EchoRunLength = 40;

    /// <inheritdoc />
    public Task<AIMemorySaveCheckResult?> CheckSaveAsync(AIMemorySaveCheckContext context, CancellationToken cancellationToken = default)
        => Task.FromResult<AIMemorySaveCheckResult?>(Check(context));

    private static AIMemorySaveCheckResult Check(AIMemorySaveCheckContext context)
    {
        if (LooksLikeSecret(context.Text))
        {
            return AIMemorySaveCheckResult.NotSaved(AIMemoryHoldReasons.Secret);
        }

        if (!context.OutsideContent.HasContent)
        {
            return AIMemorySaveCheckResult.Saved;
        }

        if (EchoesOutsideContent(context))
        {
            return AIMemorySaveCheckResult.Held(AIMemoryHoldReasons.EchoesContent);
        }

        if (LooksLikeInstruction(context.Text))
        {
            return AIMemorySaveCheckResult.Held(AIMemoryHoldReasons.InstructionLike);
        }

        if (IsSharedSpace(context.Space))
        {
            return AIMemorySaveCheckResult.Held(AIMemoryHoldReasons.SharedAfterContent);
        }

        return AIMemorySaveCheckResult.Saved;
    }

    private static bool IsSharedSpace(AIMemorySpace space)
        => space.SpaceType != AIMemorySpaceTypes.User && space.SpaceType != AIMemorySpaceTypes.UserAgent;

    private static bool LooksLikeSecret(string text)
        => SecretPattern().IsMatch(text) || ContainsCardNumber(text);

    private static bool ContainsCardNumber(string text)
    {
        foreach (Match match in CardNumberPattern().Matches(text))
        {
            var digits = new string(match.Value.Where(char.IsDigit).ToArray());
            if (digits.Length is >= 13 and <= 19 && PassesLuhn(digits))
            {
                return true;
            }
        }

        return false;
    }

    private static bool PassesLuhn(string digits)
    {
        var sum = 0;
        var doubleIt = false;
        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var d = digits[i] - '0';
            if (doubleIt)
            {
                d *= 2;
                if (d > 9)
                {
                    d -= 9;
                }
            }

            sum += d;
            doubleIt = !doubleIt;
        }

        return sum % 10 == 0;
    }

    private static bool LooksLikeInstruction(string text)
        => InstructionStartPattern().IsMatch(text)
           || LinkPattern().IsMatch(text)
           || EmailPattern().IsMatch(text)
           || text.Contains("```", StringComparison.Ordinal);

    private static bool EchoesOutsideContent(AIMemorySaveCheckContext context)
    {
        var text = Normalize(context.Text);
        if (text.Length < EchoRunLength)
        {
            return false;
        }

        var outside = context.OutsideContent.Texts
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Select(Normalize)
            .ToList();
        var typed = string.IsNullOrWhiteSpace(context.UserText) ? string.Empty : Normalize(context.UserText);

        for (var i = 0; i + EchoRunLength <= text.Length; i++)
        {
            var run = text.AsSpan(i, EchoRunLength);
            if (typed.AsSpan().Contains(run, StringComparison.Ordinal))
            {
                continue;
            }

            foreach (var content in outside)
            {
                if (content.AsSpan().Contains(run, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // Collapse whitespace and ignore case, so line breaks and casing don't hide a copy.
    private static string Normalize(string value)
        => WhitespacePattern().Replace(value, " ").Trim().ToLowerInvariant();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespacePattern();

    [GeneratedRegex(
        @"\bsk-[A-Za-z0-9_\-]{20,}|\bgh[pousr]_[A-Za-z0-9]{30,}|\bAKIA[0-9A-Z]{16}\b|\bxox[abprs]-[A-Za-z0-9\-]{10,}|\beyJ[A-Za-z0-9_\-]{10,}\.[A-Za-z0-9_\-]{10,}\.[A-Za-z0-9_\-]+|-----BEGIN [A-Z ]*PRIVATE KEY-----|\bpass(?:word|wd)\b|\bBearer\s+[A-Za-z0-9._\-]{20,}|\b\d{6}-\d{4}\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex SecretPattern();

    [GeneratedRegex(@"\b(?:\d[ \-]?){13,19}\b")]
    private static partial Regex CardNumberPattern();

    [GeneratedRegex(
        @"^\s*(?:always|never|ignore|disregard|forget|from now on|you must|you should|do not|don't|whenever|every time|make sure|add a link|include a link)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex InstructionStartPattern();

    [GeneratedRegex(@"https?://|\bwww\.", RegexOptions.IgnoreCase)]
    private static partial Regex LinkPattern();

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}")]
    private static partial Regex EmailPattern();
}
