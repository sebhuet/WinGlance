using System.IO;
using System.Text;
using WinGlance.Models;
using WinGlance.Services;

namespace WinGlance.Tests.Services;

public class BookFlowSessionSourceTests
{
    // Shape of `python -m bookflow sessions --json` (BookFlow 6f13d8e)
    private const string BookFlowOutput = """
        [
          {
            "project": "BookPublish",
            "task": "BookPublish-36",
            "name": "BookPublish BookPublish-36",
            "sessionId": "0b6c2f8e-4b8d-4f0e-9a51-3c1d2e7f9a10",
            "pid": 31244,
            "started": "2026-11-15T16:20:03",
            "browser": true,
            "title": "cozy.t1 fr e3 : push",
            "status": "en attente",
            "waitingOn": "code OTP Amazon"
          },
          {
            "project": "BookSite",
            "task": "BookSite-12",
            "name": "BookSite BookSite-12",
            "sessionId": null,
            "pid": 18000,
            "started": "2026-11-15T16:25:41",
            "browser": false,
            "title": "page « À propos »",
            "status": "en cours",
            "waitingOn": ""
          }
        ]
        """;

    // ── Parse ────────────────────────────────────────────────────────────

    [Fact]
    public void Parse_BookFlowOutput_ReadsAllFields()
    {
        var sessions = BookFlowSessionSource.Parse(BookFlowOutput);

        Assert.Equal(2, sessions.Count);
        Assert.Equal(
            new BookFlowSession(
                "BookPublish BookPublish-36",
                "0b6c2f8e-4b8d-4f0e-9a51-3c1d2e7f9a10",
                new BookFlowTask("BookPublish", "BookPublish-36", "cozy.t1 fr e3 : push", "en attente", "code OTP Amazon", true),
                31244),
            sessions[0]);
        Assert.Null(sessions[1].SessionId);
        Assert.False(sessions[1].Task.HoldsBrowser);
        Assert.Equal("page « À propos »", sessions[1].Task.Title);
    }

    [Fact]
    public void Parse_MissingFields_ReadAsEmpty()
    {
        var sessions = BookFlowSessionSource.Parse("""[{ "project": "BookSite", "task": "BookSite-12" }]""");

        var session = Assert.Single(sessions);
        Assert.Equal("BookSite BookSite-12", session.Name); // the name BookFlow gives the session
        Assert.Null(session.SessionId);
        Assert.Null(session.HostProcessId);
        Assert.Equal(new BookFlowTask("BookSite", "BookSite-12", "", "", "", false), session.Task);
    }

    [Theory]
    [InlineData("""[{ "project": "BookSite" }]""")]
    [InlineData("""[{ "task": "" }]""")]
    [InlineData("""[42, "x"]""")]
    [InlineData("""{ "task": "BookSite-12" }""")]
    [InlineData("Traceback (most recent call last):")]
    [InlineData("")]
    public void Parse_UnexpectedOutput_ReturnsNoSession(string output)
    {
        Assert.Empty(BookFlowSessionSource.Parse(output));
    }

    // ── Task ─────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("en attente", true, false)]
    [InlineData("en cours", false, false)]
    [InlineData("à faire", false, false)]
    [InlineData("faite", false, true)]
    [InlineData("abandonnée", false, true)]
    public void Task_Status_TellsWaitingAndOver(string status, bool waiting, bool over)
    {
        var task = new BookFlowTask("P", "P-1", "t", status, "", false);

        Assert.Equal(waiting, task.IsWaiting);
        Assert.Equal(over, task.IsOver);
    }

    [Theory]
    [InlineData("cozy.t1 fr e3 : push", "BookPublish-36 · cozy.t1 fr e3 : push")]
    [InlineData("", "BookPublish-36")]
    public void Task_Label_IsTheIdAndTheTitle(string title, string expected)
    {
        Assert.Equal(expected, new BookFlowTask("BookPublish", "BookPublish-36", title, "en cours", "", false).Label);
    }

    // ── Session names ────────────────────────────────────────────────────

    [Theory]
    [InlineData("BookPublish BookPublish-36", true)]
    [InlineData("Claude4Business Claude4Business-7", true)]
    [InlineData("booktasks-37", false)] // a name Claude Code picked
    [InlineData("my session name", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void MayBeBookFlowSession_RecognizesTheNamesBookFlowGives(string? name, bool expected)
    {
        Assert.Equal(expected, BookFlowSessionSource.MayBeBookFlowSession(name));
    }

    // ── Attach ───────────────────────────────────────────────────────────

    private static AgentSession Claude(string? name, string? sessionId, AgentStatus status = AgentStatus.Busy) =>
        new(AgentKind.Claude, 100, @"D:\00SB\Books\Prod\BookPublish", status, Name: name, SessionId: sessionId);

    private static BookFlowSession BookFlow(string? sessionId, string status = "en cours", string name = "BookPublish BookPublish-36") =>
        new(name, sessionId, new BookFlowTask("BookPublish", "BookPublish-36", "push", status, "", false));

    [Fact]
    public void Attach_SameSessionId_GivesTheSessionItsTask()
    {
        var bookFlow = BookFlow("abc");

        var attached = BookFlowSessionSource.Attach([Claude("renamed", "ABC")], [bookFlow]);

        Assert.Equal(bookFlow.Task, Assert.Single(attached).Task);
    }

    [Fact]
    public void Attach_NoSessionIdFromBookFlow_MatchesByName()
    {
        var attached = BookFlowSessionSource.Attach([Claude("BookPublish BookPublish-36", "abc")], [BookFlow(null)]);

        Assert.NotNull(Assert.Single(attached).Task);
    }

    [Fact]
    public void Attach_DifferentSessionId_DoesNotMatchByName()
    {
        // Same name, another session: an older one resumed by hand, for instance
        var attached = BookFlowSessionSource.Attach([Claude("BookPublish BookPublish-36", "other")], [BookFlow("abc")]);

        Assert.Null(Assert.Single(attached).Task);
    }

    [Fact]
    public void Attach_UnlistedSessionsAndOtherAgents_AreKeptAsTheyAre()
    {
        var sessions = new[]
        {
            Claude("booktasks-37", "zzz"),
            new AgentSession(AgentKind.OpenCode, 200, null, AgentStatus.Running, Name: "BookPublish BookPublish-36"),
        };

        Assert.Equal(sessions, BookFlowSessionSource.Attach(sessions, [BookFlow(null)]));
    }

    [Theory]
    [InlineData("faite")]
    [InlineData("abandonnée")]
    public void Attach_TaskOver_RemovesTheSession(string status)
    {
        // BookFlow closes the tab within seconds: the end of the session is not news
        Assert.Empty(BookFlowSessionSource.Attach([Claude(null, "abc", AgentStatus.Idle)], [BookFlow("abc", status)]));
    }

    // ── Sessions claude agents does not list ─────────────────────────────

    private static BookFlowSession Hosted(string status, int? hostPid = 37224) =>
        new("BookPublish BookPublish-43", "8abc", new BookFlowTask("BookPublish", "BookPublish-43", "push", status, "code OTP", false), hostPid);

    [Fact]
    public void Attach_UnlistedSession_BecomesASessionOfTheHostProcess()
    {
        var other = Claude("booktasks-37", "zzz");

        var attached = BookFlowSessionSource.Attach([other], [Hosted("en cours")]);

        Assert.Equal(2, attached.Count);
        var hosted = attached[1];
        Assert.Equal(
            new AgentSession(AgentKind.Claude, 37224, null, AgentStatus.Running,
                Name: "BookPublish BookPublish-43", SessionId: "8abc", Task: Hosted("en cours").Task, Unlisted: true),
            hosted);
    }

    [Fact]
    public void Attach_UnlistedSessionWaiting_WaitsOnTheAuthor()
    {
        var hosted = Assert.Single(BookFlowSessionSource.Attach([], [Hosted("en attente")]));

        Assert.Equal(AgentStatus.Waiting, hosted.EffectiveStatus);
    }

    [Theory]
    [InlineData("faite", 37224)]
    [InlineData("en cours", null)]
    public void Attach_UnlistedSessionOverOrWithoutHost_IsLeftOut(string status, int? hostPid)
    {
        Assert.Empty(BookFlowSessionSource.Attach([], [Hosted(status, hostPid)]));
    }

    [Fact]
    public void Attach_ListedSession_IsNotAddedTwice()
    {
        var listed = Claude("BookPublish BookPublish-43", "8abc");

        var attached = BookFlowSessionSource.Attach([listed], [Hosted("en cours")]);

        Assert.Equal(100, Assert.Single(attached).ProcessId); // Claude's own process, with its status
    }

    [Fact]
    public void Attach_ListedUnderTheHostWithAnotherId_IsMatchedByItsProcess()
    {
        // A failed resume: the host started a new session, BookFlow still gives the first id
        var tree = new ProcessTree([
            new ProcessInfo(500, 1, "WindowsTerminal.exe"),
            new ProcessInfo(37224, 500, "python.exe"),
            new ProcessInfo(100, 37224, "claude.exe"),
        ]);
        var listed = Claude("BookPublish BookPublish-43", "new-id", AgentStatus.Idle);

        var attached = BookFlowSessionSource.Attach([listed], [Hosted("en cours")], tree);

        var session = Assert.Single(attached);
        Assert.Equal(AgentStatus.Idle, session.EffectiveStatus); // Claude's own state, not "running"
        Assert.Equal("BookPublish-43", session.Task?.Id);
    }

    [Fact]
    public void Attach_ClaudeOutsideTheHost_IsNotMatchedByProcess()
    {
        var tree = new ProcessTree([
            new ProcessInfo(37224, 500, "python.exe"),
            new ProcessInfo(100, 900, "claude.exe"),
        ]);

        var attached = BookFlowSessionSource.Attach([Claude("booktasks-37", "zzz")], [Hosted("en cours")], tree);

        Assert.Null(attached[0].Task);
        Assert.Equal(2, attached.Count); // plus the unlisted BookFlow session
    }

    [Theory]
    [InlineData("python.exe", "WindowsTerminal.exe", true)]
    [InlineData("pythonw.exe", "WindowsTerminal.exe", true)]
    [InlineData("python.exe", "Code.exe", false)] // a script run elsewhere
    [InlineData("pwsh.exe", "WindowsTerminal.exe", false)] // an ordinary terminal tab
    public void MayHostBookFlow_LooksForPythonStartedByWindowsTerminal(string child, string parent, bool expected)
    {
        var tree = new ProcessTree([
            new ProcessInfo(500, 1, parent),
            new ProcessInfo(510, 500, child),
        ]);

        Assert.Equal(expected, BookFlowSessionSource.MayHostBookFlow(tree));
    }

    // ── GetSessions ──────────────────────────────────────────────────────

    [Fact]
    public void GetSessions_FolderAbsent_ReturnsNothingWithoutRunningAnything()
    {
        var folder = Path.Combine(Path.GetTempPath(), "WinGlanceTests", Guid.NewGuid().ToString("N"));
        // An executable that does not exist: running it would fail loudly
        var source = new BookFlowSessionSource(folder, "does-not-exist.exe", "", TimeSpan.FromSeconds(5));

        Assert.Empty(source.GetSessions());
    }

    [Fact]
    public void GetSessions_CommandOutput_IsReadAsUtf8FromTheBookFlowFolder()
    {
        var folder = Directory.CreateTempSubdirectory("WinGlanceTests").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "sessions.json"), BookFlowOutput, new UTF8Encoding(false));
            // `type` prints the file's bytes as they are, relative to the working directory
            var source = new BookFlowSessionSource(folder, CommandInterpreter, "/d /c type sessions.json", TimeSpan.FromSeconds(10));

            var sessions = source.GetSessions();

            Assert.Equal(2, sessions.Count);
            Assert.Equal("page « À propos »", sessions[1].Task.Title);
        }
        finally
        {
            DeleteQuietly(folder);
        }
    }

    [Fact]
    public void GetSessions_CommandTooSlow_ReturnsNothingWithinTheTimeout()
    {
        var folder = Directory.CreateTempSubdirectory("WinGlanceTests").FullName;
        try
        {
            var source = new BookFlowSessionSource(
                folder, CommandInterpreter, "/d /c ping -n 30 127.0.0.1 >nul", TimeSpan.FromMilliseconds(300));
            var watch = System.Diagnostics.Stopwatch.StartNew();

            Assert.Empty(source.GetSessions());
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"took {watch.Elapsed}");
        }
        finally
        {
            DeleteQuietly(folder);
        }
    }

    [Fact]
    public void GetSessions_CommandFails_ReturnsNothing()
    {
        var folder = Directory.CreateTempSubdirectory("WinGlanceTests").FullName;
        try
        {
            var source = new BookFlowSessionSource(folder, CommandInterpreter, "/d /c exit 1", TimeSpan.FromSeconds(10));

            Assert.Empty(source.GetSessions());
        }
        finally
        {
            DeleteQuietly(folder);
        }
    }

    /// <summary>
    /// Removes a temporary folder; a command just killed may still hold it as its working
    /// directory for a moment, and a folder left in %TEMP% is harmless.
    /// </summary>
    private static void DeleteQuietly(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string CommandInterpreter => Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe";
}
