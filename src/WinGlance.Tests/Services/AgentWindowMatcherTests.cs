using WinGlance.Models;
using WinGlance.Services;

namespace WinGlance.Tests.Services;

public class AgentWindowMatcherTests
{
    // Process layout observed with VS Code: one main process owns every window; each window has
    // its own extension host (where the Claude extension runs claude.exe), and one ptyHost serves
    // the integrated terminals of all windows.
    private const int VsCodeMain = 100;
    private const int ExtensionHostA = 201;
    private const int ExtensionHostB = 202;
    private const int ClaudeInA = 301;
    private const int ClaudeInB = 302;
    private const int PtyHost = 400;
    private const int TerminalShell = 401;
    private const int OpenCodeInTerminal = 402;

    private static readonly ProcessTree VsCodeTree = new([
        new ProcessInfo(1, 0, "explorer.exe"),
        new ProcessInfo(VsCodeMain, 1, "Code.exe"),
        new ProcessInfo(ExtensionHostA, VsCodeMain, "Code.exe"),
        new ProcessInfo(ExtensionHostB, VsCodeMain, "Code.exe"),
        new ProcessInfo(ClaudeInA, ExtensionHostA, "claude.exe"),
        new ProcessInfo(ClaudeInB, ExtensionHostB, "claude.exe"),
        new ProcessInfo(PtyHost, VsCodeMain, "Code.exe"),
        new ProcessInfo(TerminalShell, PtyHost, "powershell.exe"),
        new ProcessInfo(OpenCodeInTerminal, TerminalShell, "opencode.exe"),
    ]);

    private static TrackedWindow Window(int hwnd, int processId, string title) =>
        new((IntPtr)hwnd, "Code", "VS Code") { ProcessId = (uint)processId, Title = title };

    private static AgentSession Claude(int pid, string cwd, AgentStatus status = AgentStatus.Busy) =>
        new(AgentKind.Claude, pid, cwd, status);

    private static readonly TrackedWindow BookWindow =
        Window(1, VsCodeMain, "README.md - BookAmPlus - Visual Studio Code");

    private static readonly TrackedWindow GlanceWindow =
        Window(2, VsCodeMain, "● PreviewTab.xaml - WinGlance - Visual Studio Code");

    // ── Match ────────────────────────────────────────────────────────────

    [Fact]
    public void Match_WindowsSharingOneProcess_AreToldApartByTheFolderInTheirTitle()
    {
        var badges = AgentWindowMatcher.Match(
            [BookWindow, GlanceWindow],
            [
                Claude(ClaudeInA, @"w:\00_DEV\BookAmPlus", AgentStatus.Busy),
                Claude(ClaudeInB, @"z:\My Drive\00_DEV\WinGlance", AgentStatus.Idle),
            ],
            VsCodeTree);

        Assert.Equal(AgentStatus.Busy, badges[BookWindow.Hwnd].Status);
        Assert.Equal(AgentStatus.Idle, badges[GlanceWindow.Hwnd].Status);
    }

    [Fact]
    public void Match_AgentInIntegratedTerminalSubfolder_FindsItsWorkspaceWindow()
    {
        var openCode = new AgentSession(
            AgentKind.OpenCode, OpenCodeInTerminal, @"z:\My Drive\00_DEV\WinGlance\src", AgentStatus.Running);

        var badges = AgentWindowMatcher.Match([BookWindow, GlanceWindow], [openCode], VsCodeTree);

        Assert.Equal("OpenCode · running", Assert.Single(badges, b => b.Key == GlanceWindow.Hwnd).Value.Text);
        Assert.Single(badges);
    }

    [Fact]
    public void Match_SingleWindowForTheHostProcess_IsUsedWithoutTitleMatch()
    {
        var tree = new ProcessTree([
            new ProcessInfo(500, 1, "WindowsTerminal.exe"),
            new ProcessInfo(501, 500, "pwsh.exe"),
            new ProcessInfo(502, 501, "claude.exe"),
        ]);
        var terminal = Window(9, 500, "Windows PowerShell");

        var badges = AgentWindowMatcher.Match([terminal], [Claude(502, @"C:\unrelated")], tree);

        Assert.True(badges.ContainsKey(terminal.Hwnd));
    }

    // Process layout observed with BookFlow (2026-11-21): one WindowsTerminal process owns a
    // window per session; each window runs a BookFlow host (python) that runs claude
    private static readonly ProcessTree BookFlowTree = new([
        new ProcessInfo(500, 1, "WindowsTerminal.exe"),
        new ProcessInfo(510, 500, "python.exe"),
        new ProcessInfo(511, 510, "claude.exe"),
        new ProcessInfo(520, 500, "python.exe"),
        new ProcessInfo(521, 520, "claude.exe"),
    ]);

    private static AgentSession NamedClaude(int pid, string cwd, string name, AgentStatus status) =>
        new(AgentKind.Claude, pid, cwd, status, Name: name);

    [Fact]
    public void Match_TerminalWindowsSharingOneProcess_AreToldApartByTheSessionNameInTheirTitle()
    {
        var publish = Window(1, 500, "✳ BookPublish BookPublish-43");
        var shelf = Window(2, 500, "◐ BookShelf BookShelf-32");

        var badges = AgentWindowMatcher.Match(
            [publish, shelf],
            [
                NamedClaude(511, @"D:\00SB\Books\Prod\BookPublish", "BookPublish BookPublish-43", AgentStatus.Waiting),
                NamedClaude(521, @"D:\00SB\Books\Prod\BookShelf", "BookShelf BookShelf-32", AgentStatus.Busy),
            ],
            BookFlowTree);

        Assert.Equal(AgentStatus.Waiting, badges[publish.Hwnd].Status);
        Assert.Equal(AgentStatus.Busy, badges[shelf.Hwnd].Status);
    }

    // Observed 2026-11-21: six BookFlow windows in one WindowsTerminal process; BookLinkedin's
    // session waits on Claude Code's "trust this folder" prompt, unlisted, its window titled "claude"
    [Fact]
    public void Match_UnlistedSessionOnAStartupPrompt_TakesTheLastFreeWindowAndWaits()
    {
        var publish = Window(1, 500, "◑ BookPublish BookPublish-43");
        var linkedin = Window(2, 500, "claude");
        var unlisted = new AgentSession(AgentKind.Claude, 520, null, AgentStatus.Running,
            Name: "BookLinkedin BookLinkedin-4", Unlisted: true);

        var badges = AgentWindowMatcher.Match(
            [publish, linkedin],
            [NamedClaude(511, @"D:\00SB\Books\Prod\BookPublish", "BookPublish BookPublish-43", AgentStatus.Busy), unlisted],
            BookFlowTree);

        Assert.Equal(AgentStatus.Busy, badges[publish.Hwnd].Status);
        Assert.Equal(AgentStatus.Waiting, badges[linkedin.Hwnd].Status);
        Assert.Equal("startup prompt", badges[linkedin.Hwnd].StatusText);
    }

    [Fact]
    public void Match_SeveralWindowsOnTheStartupPrompt_EachWaitsFromItsTitle()
    {
        // Observed 2026-11-21: eight windows titled "claude" at once, none listed, BookFlow too slow
        var first = Window(1, 500, "claude");
        var second = Window(2, 500, "claude");
        var working = Window(3, 500, "◐ BookShelf BookShelf-30");

        var badges = AgentWindowMatcher.Match([first, second, working], [], BookFlowTree);

        Assert.Equal(AgentStatus.Waiting, badges[first.Hwnd].Status);
        Assert.Equal("startup prompt", badges[second.Hwnd].StatusText);
        Assert.Equal(AgentStatus.Busy, badges[working.Hwnd].Status);
    }

    [Fact]
    public void Match_ClaudeTitleWithoutClaudeProcess_GetsNoBadge()
    {
        // A terminal whose title says "claude" but runs no Claude Code
        var tree = new ProcessTree([
            new ProcessInfo(700, 1, "WindowsTerminal.exe"),
            new ProcessInfo(701, 700, "pwsh.exe"),
        ]);

        Assert.Empty(AgentWindowMatcher.Match([Window(1, 700, "claude"), Window(2, 700, "✳ notes")], [], tree));
    }

    [Fact]
    public void Match_OrdinaryTitleInAClaudeTerminal_GetsNoBadge()
    {
        var badges = AgentWindowMatcher.Match([Window(1, 500, "Windows PowerShell"), Window(2, 500, "x")], [], BookFlowTree);

        Assert.Empty(badges);
    }

    [Fact]
    public void Match_WindowWithAListedSession_KeepsItsSessionOnly()
    {
        var publish = Window(1, 500, "✳ BookPublish BookPublish-43");
        var other = Window(2, 500, "Windows PowerShell");

        var badges = AgentWindowMatcher.Match(
            [publish, other],
            [NamedClaude(511, @"D:\x\BookPublish", "BookPublish BookPublish-43", AgentStatus.Waiting)],
            BookFlowTree);

        Assert.Equal("Claude · needs input", badges[publish.Hwnd].Text);
    }

    [Theory]
    [InlineData("claude", true)]
    [InlineData(" Claude ", true)]
    [InlineData("✳ BookShelf BookShelf-30", true)]
    [InlineData("◑ x", true)]
    [InlineData("✳", false)]
    [InlineData("claude code docs - Chrome", false)]
    [InlineData("Windows PowerShell", false)]
    public void IsClaudeTitle_RecognizesTheTitlesClaudeCodeSets(string title, bool expected)
    {
        Assert.Equal(expected, AgentWindowMatcher.IsClaudeTitle(title));
    }

    [Fact]
    public void Match_ListedSessionWithoutTitleMatch_IsNotAssignedByElimination()
    {
        var publish = Window(1, 500, "◑ BookPublish BookPublish-43");
        var other = Window(2, 500, "Windows PowerShell");

        var badges = AgentWindowMatcher.Match(
            [publish, other],
            [
                NamedClaude(511, @"D:\x\BookPublish", "BookPublish BookPublish-43", AgentStatus.Busy),
                NamedClaude(521, @"D:\x\BookShelf", "BookShelf BookShelf-32", AgentStatus.Busy),
            ],
            BookFlowTree);

        Assert.Equal([publish.Hwnd], badges.Keys);
    }

    [Theory]
    [InlineData("claude", AgentStatus.Waiting)]
    [InlineData("◐ BookPublish BookPublish-43", AgentStatus.Busy)]
    [InlineData("◓ x", AgentStatus.Busy)]
    [InlineData("⠂ x", AgentStatus.Busy)]
    [InlineData("✳ BookPublish BookPublish-43", AgentStatus.Idle)]
    [InlineData("Windows PowerShell", AgentStatus.Running)]
    [InlineData("", AgentStatus.Running)]
    public void WithTitleStatus_ReadsClaudeCodesTitle(string title, AgentStatus expected)
    {
        var session = new AgentSession(AgentKind.Claude, 1, null, AgentStatus.Running, Unlisted: true);

        Assert.Equal(expected, AgentWindowMatcher.WithTitleStatus(session, title).Status);
    }

    [Theory]
    [InlineData("✳ BookPublish BookPublish-43", true)]
    [InlineData("BookPublish BookPublish-43", true)]
    [InlineData("⠂ bookpublish bookpublish-43 ", true)]
    [InlineData("✳ BookPublish BookPublish-43 - notes", false)]
    [InlineData("✳ BookPublish BookPublish-4", false)]
    [InlineData("Windows PowerShell", false)]
    public void PickBySessionName_MatchesTheTitleWithoutItsStatusGlyph(string title, bool matches)
    {
        var window = Window(1, 500, title);
        var other = Window(2, 500, "✳ Another session");

        var picked = AgentWindowMatcher.PickBySessionName([window, other], "BookPublish BookPublish-43");

        Assert.Equal(matches ? window : null, picked);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void PickBySessionName_NoName_ReturnsNull(string? name)
    {
        Assert.Null(AgentWindowMatcher.PickBySessionName([Window(1, 500, "✳ x")], name));
    }

    [Fact]
    public void PickBySessionName_SameNameInTwoWindows_ReturnsNull()
    {
        var first = Window(1, 500, "✳ BookPublish BookPublish-43");
        var second = Window(2, 500, "◐ BookPublish BookPublish-43");

        Assert.Null(AgentWindowMatcher.PickBySessionName([first, second], "BookPublish BookPublish-43"));
    }

    [Fact]
    public void Match_TerminalTabNotActive_FallsBackToTheFolderAndElseStaysUnassigned()
    {
        // The window shows another tab's title: no name match, and no folder in the title either
        var publish = Window(1, 500, "Windows PowerShell");
        var shelf = Window(2, 500, "◐ BookShelf BookShelf-32");

        var badges = AgentWindowMatcher.Match(
            [publish, shelf],
            [NamedClaude(511, @"D:\00SB\Books\Prod\BookPublish", "BookPublish BookPublish-43", AgentStatus.Waiting)],
            BookFlowTree);

        // The session stays unassigned; the BookShelf window only shows what its own title says
        Assert.Equal([shelf.Hwnd], badges.Keys);
        Assert.Equal(AgentStatus.Busy, badges[shelf.Hwnd].Status);
    }

    [Fact]
    public void Match_NearestWindowOwningAncestor_Wins()
    {
        // A standalone terminal started from VS Code: the terminal window is the nearer host
        var tree = new ProcessTree([
            new ProcessInfo(VsCodeMain, 1, "Code.exe"),
            new ProcessInfo(600, VsCodeMain, "WindowsTerminal.exe"),
            new ProcessInfo(601, 600, "claude.exe"),
        ]);
        var terminal = Window(9, 600, "claude");

        var badges = AgentWindowMatcher.Match(
            [BookWindow, GlanceWindow, terminal], [Claude(601, @"z:\My Drive\00_DEV\WinGlance")], tree);

        Assert.Equal([terminal.Hwnd], badges.Keys);
    }

    [Fact]
    public void Match_SameFolderNameInTwoWindows_LeavesTheSessionUnassigned()
    {
        var first = Window(1, VsCodeMain, "a.cs - WinGlance - Visual Studio Code");
        var second = Window(2, VsCodeMain, "b.cs - WinGlance - Visual Studio Code");

        var badges = AgentWindowMatcher.Match(
            [first, second], [Claude(ClaudeInA, @"z:\My Drive\00_DEV\WinGlance")], VsCodeTree);

        Assert.Empty(badges);
    }

    [Fact]
    public void Match_NoTitleNamesTheFolder_LeavesTheSessionUnassigned()
    {
        var badges = AgentWindowMatcher.Match(
            [BookWindow, GlanceWindow], [Claude(ClaudeInA, @"C:\elsewhere\Other")], VsCodeTree);

        Assert.Empty(badges);
    }

    [Fact]
    public void Match_SessionOutsideAnyTrackedWindow_IsIgnored()
    {
        // e.g. a background session run by the Claude supervisor, which has no window
        var tree = new ProcessTree([new ProcessInfo(700, 1, "claude.exe"), new ProcessInfo(701, 700, "claude.exe")]);

        var badges = AgentWindowMatcher.Match([BookWindow], [Claude(701, @"w:\00_DEV\BookAmPlus")], tree);

        Assert.Empty(badges);
    }

    [Fact]
    public void Match_WindowWithoutProcessId_IsNeverAHost()
    {
        var window = Window(5, 0, "BookAmPlus");
        var tree = new ProcessTree([new ProcessInfo(800, 0, "claude.exe")]);

        Assert.Empty(AgentWindowMatcher.Match([window], [Claude(800, @"w:\00_DEV\BookAmPlus")], tree));
    }

    [Fact]
    public void Match_SessionsSharingAWindow_AreAggregatedIntoOneBadge()
    {
        var tree = new ProcessTree([
            new ProcessInfo(500, 1, "WindowsTerminal.exe"),
            new ProcessInfo(501, 500, "claude.exe"),
            new ProcessInfo(502, 500, "claude.exe"),
        ]);
        var terminal = Window(9, 500, "Terminal");

        var badges = AgentWindowMatcher.Match(
            [terminal],
            [Claude(501, @"C:\a", AgentStatus.Busy), new AgentSession(AgentKind.Claude, 502, @"C:\b", AgentStatus.Waiting, "permission prompt")],
            tree);

        var badge = badges[terminal.Hwnd];
        Assert.Equal(AgentStatus.Waiting, badge.Status);
        Assert.Equal("Claude · permission prompt +1", badge.Text);
    }

    [Fact]
    public void Match_NoSessions_ReturnsEmpty()
    {
        Assert.Empty(AgentWindowMatcher.Match([BookWindow], [], VsCodeTree));
    }

    // ── PickByWorkingDirectory ───────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void PickByWorkingDirectory_NoDirectory_ReturnsNull(string? cwd)
    {
        Assert.Null(AgentWindowMatcher.PickByWorkingDirectory([BookWindow, GlanceWindow], cwd));
    }

    [Fact]
    public void PickByWorkingDirectory_HigherScoreWins()
    {
        // Leaf folder (WinGlance) beats parent folder (00_DEV)
        var parentMatch = Window(1, VsCodeMain, "x - 00_DEV - Visual Studio Code");

        var picked = AgentWindowMatcher.PickByWorkingDirectory(
            [parentMatch, GlanceWindow], @"z:\My Drive\00_DEV\WinGlance");

        Assert.Same(GlanceWindow, picked);
    }

    // ── ScoreTitle ───────────────────────────────────────────────────────

    [Theory]
    // Full path shown by a terminal
    [InlineData(@"pwsh - C:\Users\me\proj", @"C:\Users\me\proj", 1000)]
    [InlineData(@"C:\Users\me\proj\src> claude", @"C:\Users\me\proj", 1000)]
    // A longer folder name is not the same folder
    [InlineData(@"C:\Users\me\proj-old", @"C:\Users\me\proj", 0)]
    // VS Code "file - Folder - app" titles
    [InlineData("README.md - WinGlance - Visual Studio Code", @"z:\My Drive\00_DEV\WinGlance", 100)]
    [InlineData("README.md - winglance - Visual Studio Code", @"z:\My Drive\00_DEV\WinGlance", 100)]
    [InlineData("README.md - WinGlance - Visual Studio Code", @"z:\My Drive\00_DEV\WinGlance\", 100)]
    [InlineData("WinGlance (Workspace) - Visual Studio Code", @"z:\My Drive\00_DEV\WinGlance", 100)]
    // A folder name holding a title separator spans several title segments
    [InlineData("notes.md - Padirac - Gouffre - Visual Studio Code", @"v:\BZ\FR\Padirac - Gouffre", 100)]
    [InlineData("notes.md - Padirac - Visual Studio Code", @"v:\BZ\FR\Padirac - Gouffre", 0)]
    // Agent started in a subfolder: the workspace folder is one level up
    [InlineData("README.md - WinGlance - Visual Studio Code", @"z:\My Drive\00_DEV\WinGlance\src", 90)]
    [InlineData("README.md - WinGlance - Visual Studio Code", @"z:\My Drive\00_DEV\WinGlance\src\a\b", 70)]
    // No match, and the drive is never a match
    [InlineData("README.md - Other - Visual Studio Code", @"z:\My Drive\00_DEV\WinGlance", 0)]
    [InlineData("C: - Visual Studio Code", @"C:\", 0)]
    [InlineData("", @"C:\work", 0)]
    [InlineData("README.md - work - Visual Studio Code", "  ", 0)]
    public void ScoreTitle_RanksFullPathThenFolderNameByDepth(string title, string cwd, int expected)
    {
        Assert.Equal(expected, AgentWindowMatcher.ScoreTitle(title, cwd));
    }
}
