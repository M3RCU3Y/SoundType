using SoundType.Core.Models;

namespace SoundType.Tests;

public sealed class TypingProgressTests
{
    [Theory]
    [InlineData("", 0, 0, false)]
    [InlineData("T\r\n", 2, 1, false)]
    [InlineData("T\n", 2, 1, false)]
    [InlineData("T👩‍💻pe", 4, 3, false)]
    [InlineData("Te\u0301pe", 4, 3, false)]
    [InlineData("Type", 4, 4, true)]
    [InlineData("Type!", 5, 4, false)]
    public void ComparesTextElementsAndCountsExtras(string input, int count, int correct, bool complete)
    {
        Span<bool> matches = stackalloc bool[4];
        var progress = TypingProgress.Measure(input, "Type", matches);
        Assert.Equal(count, progress.Count);
        Assert.Equal(correct, progress.Correct);
        Assert.Equal(Math.Min(count, 4), progress.Compared);
        Assert.Equal(complete, progress.Complete);
        Assert.Equal(count == 0 ? 0 : (double)correct / count, progress.Accuracy);
    }

    [Fact]
    public void OneMistakeDoesNotHideLaterMatches()
    {
        bool[] matches = new bool[5];
        TypingProgress.Measure("Fizzy", "Fuzzy", matches);
        Assert.Equal(new[] { true, false, true, true, true }, matches);
    }
}
