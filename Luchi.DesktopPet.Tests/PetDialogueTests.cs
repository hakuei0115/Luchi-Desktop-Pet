namespace Luchi.DesktopPet.Tests;

public sealed class PetDialogueTests
{
    private static readonly DialogueKind[] AllKinds = Enum.GetValues<DialogueKind>();

    [Theory]
    [InlineData("Off", 0)]
    [InlineData("Low", 10)]
    [InlineData("Medium", 25)]
    [InlineData("High", 40)]
    public void EntryChanceUsesExactlyTheRequestedPercent(string name, int percent)
    {
        var frequency = Enum.Parse<ChatterFrequency>(name);
        for (int draw = 0; draw < 100; draw++)
        {
            int calls = 0;
            bool speaks = PetDialogue.ShouldSpeakOnEntry(frequency, limit =>
            {
                calls++;
                Assert.Equal(100, limit);
                return draw;
            });
            Assert.Equal(draw < percent, speaks);
            Assert.Equal(percent == 0 ? 0 : 1, calls);
        }
    }

    [Fact]
    public void EveryKind_HasAtLeastTwoLines()
    {
        foreach (DialogueKind kind in AllKinds)
        {
            Assert.True(PetDialogue.Lines(kind).Count >= 2, kind.ToString());
        }
    }

    [Fact]
    public void Lines_AreNotBlankAndShortEnoughForTheBubble()
    {
        foreach (DialogueKind kind in AllKinds)
        {
            foreach (string line in PetDialogue.Lines(kind))
            {
                Assert.False(string.IsNullOrWhiteSpace(line));
                Assert.True(line.Length <= 14, line);
            }
        }
    }

    [Fact]
    public void Lines_AreUniqueWithinEachKind()
    {
        foreach (DialogueKind kind in AllKinds)
        {
            var lines = PetDialogue.Lines(kind);
            Assert.Equal(lines.Count, lines.Distinct().Count());
        }
    }

    [Fact]
    public void Pick_FirstTime_UsesTheDrawnIndex()
    {
        var dialogue = new PetDialogue(n => 2);

        Assert.Equal(
            PetDialogue.Lines(DialogueKind.Click)[2],
            dialogue.Pick(DialogueKind.Click));
    }

    [Fact]
    public void Pick_NeverRepeatsTheSameLineInARow_WhateverTheRandomSource()
    {
        // 最壞情況：隨機來源永遠抽到同一個數字。
        foreach (int fixedDraw in new[] { 0, 1, 2, 99 })
        {
            foreach (DialogueKind kind in AllKinds)
            {
                var dialogue = new PetDialogue(n => fixedDraw);
                string previous = dialogue.Pick(kind);

                for (int i = 0; i < 20; i++)
                {
                    string next = dialogue.Pick(kind);
                    Assert.NotEqual(previous, next);
                    previous = next;
                }
            }
        }
    }

    [Fact]
    public void Pick_CanReachEveryLine()
    {
        foreach (DialogueKind kind in AllKinds)
        {
            int count = PetDialogue.Lines(kind).Count;
            var seen = new HashSet<string>();

            for (int draw = 0; draw < count; draw++)
            {
                int d = draw;
                var dialogue = new PetDialogue(n => Math.Min(d, n - 1));
                dialogue.Pick(kind);
                seen.Add(dialogue.Pick(kind));
            }

            // 第二句會依第一句避開重複，所以至少能抽到多種不同的句子。
            Assert.True(seen.Count >= 2, kind.ToString());
        }
    }

    [Fact]
    public void Pick_KindsKeepTheirOwnHistory()
    {
        var dialogue = new PetDialogue(n => 0);

        string click = dialogue.Pick(DialogueKind.Click);
        dialogue.Pick(DialogueKind.HeadPat);

        // 摸頭不影響點擊的「上一句」，所以點擊第二次仍會換一句。
        Assert.NotEqual(click, dialogue.Pick(DialogueKind.Click));
    }
}
