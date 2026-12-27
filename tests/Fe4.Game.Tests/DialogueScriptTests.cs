using Fe4.Core.Data;
using Fe4.Game.Play;

namespace Fe4.Game.Tests;

public sealed class DialogueScriptTests
{
    private static readonly DialogueCommand Left = new(DialogueAction.SelectLeft);
    private static readonly DialogueCommand Right = new(DialogueAction.SelectRight);
    private static readonly DialogueCommand Open = new(DialogueAction.OpenBox);
    private static readonly DialogueCommand Line = new(DialogueAction.NewLine);
    private static readonly DialogueCommand Scroll = new(DialogueAction.Scroll);
    private static readonly DialogueCommand ScrollAll = new(DialogueAction.ScrollAll);
    private static readonly DialogueCommand Wait = new(DialogueAction.WaitForInput);

    [Theory]
    [InlineData(6)]
    [InlineData(3)]
    [InlineData(1)]
    public void LettersComeOneByOne(int ticks)
    {
        var script = new DialogueScript([Text("abc"), Wait], ticks);

        for (var letters = 1; letters <= 3; letters++)
        {
            for (var tick = 0; tick < ticks; tick++)
            {
                script.Tick();
                Assert.Equal("abc"[..letters], script.Left.Lines[0]);
            }
        }

        script.Tick();
        Assert.True(script.IsWaiting);
    }

    [Theory]
    [InlineData(6, 1, 7, 13, 19, 25)]
    [InlineData(3, 1, 4, 7, 10, 13)]
    [InlineData(1, 4)] // The original makes one in four frames sound.
    public void LettersAndSpacesAreHeardWhenTheyCome(int ticks, params int[] expected)
    {
        var script = new DialogueScript([Text("a b･c"), Wait, Text("d")], ticks);

        var heard = Enumerable.Range(1, 40).Where(_ =>
        {
            script.Tick();
            return script.IsLetterHeard;
        });

        Assert.Equal(expected, heard);
        Assert.True(script.IsWaiting);
    }

    [Fact]
    public void TextThatIsShownAtOnceIsNotHeard()
    {
        var script = new DialogueScript([Text("abc"), Wait, Text("def"), Wait], 3);

        script.Accept();
        script.Tick();
        Assert.False(script.IsLetterHeard);

        script.Accept();
        script.Tick();
        Assert.True(script.IsLetterHeard);
        script.Skip();
        script.Tick();
        Assert.False(script.IsLetterHeard);
    }

    [Fact]
    public void WhoDoesNotSayTheSideIsOnTheLeft()
    {
        var script = UntilWait([Open, new LoadPortrait(17), Text("Milady"), Right, Open, Text("Yes?"), Wait]);

        Assert.Equal((true, 17, "Milady"), (script.Left.IsOpen, script.Left.Portrait, script.Left.Lines[0]));
        Assert.Equal((true, null, "Yes?"), (script.Right.IsOpen, script.Right.Portrait, script.Right.Lines[0]));
        Assert.Same(script.Right, script.Active);
    }

    [Fact]
    public void BothCanBeThereFromTheStart()
    {
        var script = new DialogueScript([Left, Text("I am home"), Right, Text("Welcome"), Wait], 1, present: (6, 17));

        Assert.Equal((true, 6, true, 17), (script.Left.IsOpen, script.Left.Portrait, script.Right.IsOpen, script.Right.Portrait));
        script.Accept();
        Assert.Equal(("I am home", "Welcome"), (script.Left.Lines[0], script.Right.Lines[0]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AfterScrollingTheTextStartsAtTheTop(bool isHurried)
    {
        var script = UntilWait([.. ThreeLines("a"), Wait, Scroll, Text("next"), Wait], isHurried);
        Assert.Equal(["a1", "a2", "a3"], script.Left.Lines);

        Go(script, isHurried);

        Assert.Equal(["next", "", ""], script.Left.Lines);
        Assert.Equal(0, script.Left.Scrolled);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScrollingBothKeepsWhoTalks(bool isHurried)
    {
        var script = UntilWait([.. ThreeLines("a"), Right, .. ThreeLines("b"), Wait, ScrollAll, Text("next"), Wait], isHurried);
        Assert.Equal(["a1", "a2", "a3"], script.Left.Lines);
        Assert.Equal(["b1", "b2", "b3"], script.Right.Lines);

        Go(script, isHurried);

        Assert.Equal(["", "", ""], script.Left.Lines);
        Assert.Equal(["next", "", ""], script.Right.Lines);
    }

    [Fact]
    public void ScrollingTakesAsLongAsInTheOriginal()
    {
        var script = UntilWait([.. ThreeLines("a"), Wait, Scroll, Wait]);
        script.Accept();

        // Three lines of 16 pixels, 2 in each frame.
        for (var tick = 1; tick < 24; tick++)
        {
            script.Tick();
            Assert.Equal(tick * 2 % 16, script.Left.Scrolled);
            Assert.Equal($"a{tick / 8 + 1}", script.Left.Lines[0]);
        }

        script.Tick();
        Assert.Equal(["", "", ""], script.Left.Lines);
    }

    [Fact]
    public void AFourthLinePushesTheFirstOut()
    {
        var script = UntilWait([.. ThreeLines("a"), Line, Text("a4"), Wait]);

        Assert.Equal(["a2", "a3", "a4"], script.Left.Lines);
    }

    [Fact]
    public void AcceptingShowsTheRestAndThenGoesOn()
    {
        var script = new DialogueScript([Open, new DialoguePause(16), Text("abc"), Line, Text("def"), Wait, Text("ghi"), Wait], 3);
        script.Tick();
        Assert.Equal("", script.Left.Lines[0]);

        script.Accept();
        Assert.True(script.IsWaiting);
        Assert.Equal(["abc", "def", ""], script.Left.Lines);

        script.Accept();
        Assert.False(script.IsWaiting);
        script.Tick();
        Assert.Equal("defg", script.Left.Lines[1]);
    }

    [Fact]
    public void ItIsOverAfterTheLastWait()
    {
        var script = UntilWait([Text("a"), Wait]);
        for (var tick = 0; tick < 100; tick++)
        {
            script.Tick();
        }

        Assert.True(script.IsWaiting);
        script.Accept();
        script.Tick();
        Assert.Equal((false, true), (script.IsWaiting, script.IsOver));
    }

    [Fact]
    public void SkippingEndsIt()
    {
        var script = UntilWait([Text("a"), Wait, Text("b"), Wait]);

        script.Skip();

        Assert.Equal((false, true), (script.IsWaiting, script.IsOver));
    }

    [Fact]
    public void WhoLeavesTakesTheTextAndTheFace()
    {
        var script = UntilWait(
        [
            Open, new LoadPortrait(1), Text("a"), new DialogueCommand(DialogueAction.UnloadPortrait),
            new DialogueCommand(DialogueAction.CloseBox), Wait,
        ]);

        Assert.Equal((false, null, ""), (script.Left.IsOpen, script.Left.Portrait, script.Left.Lines[0]));
    }

    [Fact]
    public void OnlyWhoTalksMovesTheMouth()
    {
        var script = new DialogueScript([Right, new DialoguePause(2), Text("abcdefghijkl"), Text("･･･"), Wait], 3);
        var mouths = new List<int>();
        while (!script.IsWaiting)
        {
            script.Tick();
            Assert.Equal(0, script.Left.Mouth);
            mouths.Add(script.Right.Mouth);
        }

        for (var tick = 0; tick < 16; tick++)
        {
            script.Tick();
        }

        Assert.Equal([0, 1, 2], mouths.Distinct().Order());
        Assert.Equal(0, script.Right.Mouth);
    }

    private static DialogueText Text(string text) => new(text);

    private static DialogueCue[] ThreeLines(string name) => [Text($"{name}1"), Line, Text($"{name}2"), Line, Text($"{name}3")];

    private static DialogueScript UntilWait(DialogueCue[] cues, bool isHurried = false)
    {
        var script = new DialogueScript(cues, 3);
        Go(script, isHurried);
        return script;
    }

    /// <summary>Goes on until the next wait.</summary>
    private static void Go(DialogueScript script, bool isHurried)
    {
        if (script.IsWaiting)
        {
            script.Accept();
        }

        if (isHurried)
        {
            script.Accept();
        }

        while (!script.IsWaiting)
        {
            script.Tick();
        }
    }
}
