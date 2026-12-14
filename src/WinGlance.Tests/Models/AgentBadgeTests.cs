using WinGlance.Models;

namespace WinGlance.Tests.Models;

public class AgentBadgeTests
{
    private static AgentSession Claude(AgentStatus status, string? waitingFor = null, string? name = null, string? cwd = null) =>
        new(AgentKind.Claude, 1, cwd, status, waitingFor, name);

    [Fact]
    public void FromSessions_NoSession_ReturnsNull()
    {
        Assert.Null(AgentBadge.FromSessions([]));
    }

    [Theory]
    [InlineData(AgentStatus.Busy, "Claude · working")]
    [InlineData(AgentStatus.Idle, "Claude · idle")]
    [InlineData(AgentStatus.Waiting, "Claude · needs input")]
    [InlineData(AgentStatus.Running, "Claude · running")]
    public void FromSessions_SingleSession_DescribesItsStatus(AgentStatus status, string expectedText)
    {
        var badge = AgentBadge.FromSessions([Claude(status)])!;

        Assert.Equal(status, badge.Status);
        Assert.Equal(expectedText, badge.Text);
    }

    [Fact]
    public void FromSessions_WaitingSession_ShowsWhatItWaitsFor()
    {
        var badge = AgentBadge.FromSessions([Claude(AgentStatus.Waiting, waitingFor: "permission prompt")])!;

        Assert.Equal("Claude · permission prompt", badge.Text);
    }

    [Fact]
    public void FromSessions_OpenCodeSession_IsLabelledOpenCode()
    {
        var badge = AgentBadge.FromSessions([new AgentSession(AgentKind.OpenCode, 1, null, AgentStatus.Running)])!;

        Assert.Equal("OpenCode · running", badge.Text);
    }

    [Fact]
    public void FromSessions_SeveralSessions_ShowsTheMostUrgentAndCountsTheOthers()
    {
        var badge = AgentBadge.FromSessions([
            Claude(AgentStatus.Idle),
            Claude(AgentStatus.Waiting, waitingFor: "input needed"),
            Claude(AgentStatus.Busy),
        ])!;

        Assert.Equal(AgentStatus.Waiting, badge.Status);
        Assert.Equal("Claude · input needed +2", badge.Text);
    }

    [Fact]
    public void FromSessions_RunningOutranksIdle()
    {
        // An OpenCode instance may be working; an idle Claude session is certainly not
        var badge = AgentBadge.FromSessions([
            Claude(AgentStatus.Idle),
            new AgentSession(AgentKind.OpenCode, 2, null, AgentStatus.Running),
        ])!;

        Assert.Equal(AgentStatus.Running, badge.Status);
    }

    [Fact]
    public void FromSessions_Details_ListsEachSessionWithNameAndFolder_MostUrgentFirst()
    {
        var badge = AgentBadge.FromSessions([
            Claude(AgentStatus.Idle, name: "winglance-bb", cwd: @"z:\My Drive\00_DEV\WinGlance"),
            Claude(AgentStatus.Busy),
        ])!;

        var lines = badge.Details.Split(Environment.NewLine);
        Assert.Equal(["Claude · working", @"Claude · idle — winglance-bb (z:\My Drive\00_DEV\WinGlance)"], lines);
    }

    [Fact]
    public void FromSessions_SameInput_ProducesEqualBadges()
    {
        // Value equality keeps TrackedWindow from raising PropertyChanged on every poll
        var first = AgentBadge.FromSessions([Claude(AgentStatus.Busy, name: "a")]);
        var second = AgentBadge.FromSessions([Claude(AgentStatus.Busy, name: "a")]);

        Assert.Equal(first, second);
    }

    // ── Background commands of an idle session ───────────────────────────

    [Theory]
    [InlineData(1, "Claude · 1 background task")]
    [InlineData(3, "Claude · 3 background tasks")]
    public void FromSessions_IdleWithBackgroundTasks_ShowsWorkInProgress(int tasks, string expectedText)
    {
        // Claude says "idle" once its turn ends, even while its background commands run
        var badge = AgentBadge.FromSessions([Claude(AgentStatus.Idle) with { BackgroundTasks = tasks }])!;

        Assert.Equal(AgentStatus.Busy, badge.Status);
        Assert.Equal(expectedText, badge.Text);
    }

    [Fact]
    public void FromSessions_BackgroundTasks_OutrankAPlainIdleSession()
    {
        var badge = AgentBadge.FromSessions([
            Claude(AgentStatus.Idle),
            Claude(AgentStatus.Idle) with { BackgroundTasks = 2 },
        ])!;

        Assert.Equal("Claude · 2 background tasks +1", badge.Text);
    }

    [Fact]
    public void FromSessions_WaitingStillOutranksBackgroundTasks()
    {
        var badge = AgentBadge.FromSessions([
            Claude(AgentStatus.Idle) with { BackgroundTasks = 2 },
            Claude(AgentStatus.Waiting, waitingFor: "permission prompt"),
        ])!;

        Assert.Equal(AgentStatus.Waiting, badge.Status);
    }

    [Theory]
    [InlineData(AgentStatus.Idle, 0, AgentStatus.Idle)]
    [InlineData(AgentStatus.Idle, 2, AgentStatus.Busy)]
    [InlineData(AgentStatus.Waiting, 2, AgentStatus.Waiting)]
    [InlineData(AgentStatus.Busy, 0, AgentStatus.Busy)]
    public void EffectiveStatus_TurnsIdleIntoBusyOnlyWithBackgroundTasks(AgentStatus status, int tasks, AgentStatus expected)
    {
        Assert.Equal(expected, (Claude(status) with { BackgroundTasks = tasks }).EffectiveStatus);
    }

    // ── Fields used by notifications ─────────────────────────────────────

    [Fact]
    public void FromSessions_ExposesTheMostUrgentSessionsAgentStatusAndProject()
    {
        var badge = AgentBadge.FromSessions([
            Claude(AgentStatus.Idle, cwd: @"w:\00_DEV\Other"),
            Claude(AgentStatus.Waiting, waitingFor: "permission prompt", cwd: @"w:\00_DEV\BookAmPlus\"),
        ])!;

        Assert.Equal("Claude", badge.AgentName);
        Assert.Equal("permission prompt", badge.StatusText);
        Assert.Equal("BookAmPlus", badge.Project);
    }

    [Theory]
    [InlineData(@"w:\00_DEV\BookAmPlus", "BookAmPlus")]
    [InlineData(@"z:\My Drive\00_DEV\WinGlance\", "WinGlance")]
    [InlineData(@"C:\", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ProjectName_IsTheLastFolder(string? workingDirectory, string? expected)
    {
        Assert.Equal(expected, AgentBadge.ProjectName(workingDirectory));
    }

    [Fact]
    public void AgentStatus_IsOrderedByUrgency()
    {
        Assert.True(AgentStatus.Idle < AgentStatus.Running);
        Assert.True(AgentStatus.Running < AgentStatus.Busy);
        Assert.True(AgentStatus.Busy < AgentStatus.Waiting);
    }

    // ── BookFlow tasks ───────────────────────────────────────────────────

    private static AgentSession BookFlowSession(string status, string waitingOn = "", bool browser = false) =>
        new(AgentKind.Claude, 1, @"D:\00SB\Books\Prod\BookPublish", AgentStatus.Idle,
            Name: "BookPublish BookPublish-36",
            Task: new BookFlowTask("BookPublish", "BookPublish-36", "cozy.t1 fr e3 : push", status, waitingOn, browser));

    [Fact]
    public void FromSessions_TaskWaiting_WaitsOnWhatTheAuthorMustDo()
    {
        var badge = AgentBadge.FromSessions([BookFlowSession("en attente", "code OTP Amazon")])!;

        Assert.Equal(AgentStatus.Waiting, badge.Status);
        Assert.Equal("Claude · code OTP Amazon", badge.Text);
        Assert.Equal("code OTP Amazon", badge.StatusText);
        Assert.Contains("code OTP Amazon", badge.Details);
    }

    [Fact]
    public void FromSessions_TaskWaitingWithoutReason_SaysTheTaskWaits()
    {
        Assert.Equal("task waiting", AgentBadge.FromSessions([BookFlowSession("en attente")])!.StatusText);
    }

    [Fact]
    public void FromSessions_TaskInProgress_KeepsClaudesStatusAndNamesTheTask()
    {
        var badge = AgentBadge.FromSessions([BookFlowSession("en cours")])!;

        Assert.Equal(AgentStatus.Idle, badge.Status);
        Assert.Equal("BookPublish-36 · cozy.t1 fr e3 : push", badge.TaskLabel);
        Assert.Equal(@"Claude · idle — BookPublish-36 · cozy.t1 fr e3 : push (D:\00SB\Books\Prod\BookPublish)", badge.Details);
        Assert.False(badge.HoldsBrowser);
    }

    [Fact]
    public void FromSessions_SessionWithoutFolder_TakesTheProjectFromItsTask()
    {
        var hosted = new AgentSession(AgentKind.Claude, 1, null, AgentStatus.Running,
            Task: new BookFlowTask("BookPublish", "BookPublish-43", "push", "en cours", "", false));

        Assert.Equal("BookPublish", AgentBadge.FromSessions([hosted])!.Project);
    }

    [Fact]
    public void FromSessions_AnySessionHoldsTheBrowser_MarksTheWindow()
    {
        var busy = new AgentSession(AgentKind.Claude, 2, @"D:\other", AgentStatus.Busy);

        var badge = AgentBadge.FromSessions([busy, BookFlowSession("en cours", browser: true)])!;

        Assert.True(badge.HoldsBrowser);
        Assert.Null(badge.TaskLabel); // the most urgent session has no task
        Assert.Contains("(Amazon browser)", badge.Details);
    }
}
