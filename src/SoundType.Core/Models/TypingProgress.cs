using System.Globalization;

namespace SoundType.Core.Models;

/// <summary>Feedback for a single practice field. Never holds the user's text or a history of keys.</summary>
public readonly record struct TypingProgress(int Count, int Correct, int Compared, bool Complete)
{
    public double Accuracy => Count == 0 ? 0 : (double)Correct / Count;

    // The built-in prompts are ASCII. Measure the input in text elements so a composed
    // accent, an emoji, or a Windows line break each occupy one position in a prompt.
    public static TypingProgress Measure(string text, string prompt, Span<bool> matches)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(matches.Length, prompt.Length);
        int count = 0, correct = 0;
        ReadOnlySpan<char> remaining = text;
        while (!remaining.IsEmpty)
        {
            int length = StringInfo.GetNextTextElementLength(remaining);
            if (count < prompt.Length)
            {
                matches[count] = length == 1 && remaining[0] == prompt[count];
                if (matches[count]) correct++;
            }
            remaining = remaining[length..];
            count++;
        }

        return new(count, correct, Math.Min(count, prompt.Length), count == prompt.Length && correct == count);
    }
}
