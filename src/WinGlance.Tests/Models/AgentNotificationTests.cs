using WinGlance.Models;

namespace WinGlance.Tests.Models;

public class AgentNotificationTests
{
    private static TrackedWindow Window(AgentStatus status, string? waitingFor = null)
    {
        var session = new AgentSession(AgentKind.Claude, 1, @"w:\00_DEV\BookAmPlus", status, waitingFor);
        return new TrackedWindow((IntPtr)1, "Code", "VS Code")
        {
            Title = "Contenus A+ Amazon - BookAmPlus - Visual Studio Code",
            Agent = AgentBadge.FromSessions([session]),
        };
    }

    [Fact]
    public void Describe_Finished_NamesTheAgentAndTheProject()
    {
        var (title, message) = AgentNotification.Describe(Window(AgentStatus.Idle), AgentTransition.Finished);

        Assert.Equal("Claude finished · BookAmPlus", title);
        Assert.Equal("Contenus A+ Amazon - BookAmPlus - Visual Studio Code", message);
    }

    [Fact]
    public void Describe_NeedsInput_SaysWhatTheAgentWaitsFor()
    {
        var (title, message) = AgentNotification.Describe(
            Window(AgentStatus.Waiting, "permission prompt"), AgentTransition.NeedsInput);

        Assert.Equal("Claude needs you · BookAmPlus", title);
        Assert.StartsWith("permission prompt" + Environment.NewLine, message);
        Assert.EndsWith("Visual Studio Code", message);
    }

    [Fact]
    public void Describe_WithoutBadge_StillReadable()
    {
        var window = new TrackedWindow((IntPtr)1, "Code", "VS Code") { Title = "Some window" };

        var (title, message) = AgentNotification.Describe(window, AgentTransition.Finished);

        Assert.Equal("Agent finished", title);
        Assert.Equal("Some window", message);
    }

    [Fact]
    public void Describe_Reminder_SaysForHowLongTheAgentHasWaited()
    {
        var window = Window(AgentStatus.Waiting);
        window.StatusSince = DateTime.UtcNow.AddMinutes(-12);

        var (title, message) = AgentNotification.Describe(window, AgentTransition.Reminder);

        Assert.StartsWith("Claude still needs you", title);
        Assert.StartsWith("Waiting for 12 min" + Environment.NewLine, message);
    }

    [Fact]
    public void Describe_BookFlowTaskWaiting_SaysWhatTheAuthorMustDo()
    {
        var session = new AgentSession(AgentKind.Claude, 1, @"D:\00SB\Books\Prod\BookPublish", AgentStatus.Idle,
            Task: new BookFlowTask("BookPublish", "BookPublish-36", "push", "en attente", "code OTP Amazon", true));
        var window = new TrackedWindow((IntPtr)1, "WindowsTerminal", "Terminal")
        {
            Title = "BookPublish BookPublish-36",
            Agent = AgentBadge.FromSessions([session]),
        };

        var (title, message) = AgentNotification.Describe(window, AgentTransition.NeedsInput);

        Assert.Equal("Claude needs you · BookPublish", title);
        Assert.StartsWith("code OTP Amazon", message);
    }
}
