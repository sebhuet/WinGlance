namespace WinGlance.Models;

/// <summary>
/// Aggregated coding agent state of one window, shown as a badge under its thumbnail.
/// A record, so that an unchanged badge compares equal and raises no PropertyChanged.
/// </summary>
/// <param name="Status">Most urgent status among the window's sessions.</param>
/// <param name="Text">Short label, e.g. "Claude · working" or "Claude · permission prompt +1".</param>
/// <param name="Details">Tooltip text with one line per session.</param>
/// <param name="Project">Folder name of the most urgent session (e.g. "BookAmPlus"), or null.</param>
/// <param name="AgentName">Tool of the most urgent session ("Claude", "OpenCode"), or null.</param>
/// <param name="StatusText">Status of the most urgent session ("permission prompt", "idle"…), or null.</param>
/// <param name="TaskLabel">
/// BookFlow task of the most urgent session ("BookPublish-36 · cozy.t1 fr e3 : push"), or null.
/// </param>
/// <param name="HoldsBrowser">True when a session of the window holds BookFlow's shared Amazon browser.</param>
public sealed record AgentBadge(
    AgentStatus Status,
    string Text,
    string Details,
    string? Project = null,
    string? AgentName = null,
    string? StatusText = null,
    string? TaskLabel = null,
    bool HoldsBrowser = false)
{
    /// <summary>
    /// Builds the badge of a window from its sessions, or returns null when there are none.
    /// </summary>
    internal static AgentBadge? FromSessions(IReadOnlyCollection<AgentSession> sessions)
    {
        if (sessions.Count == 0)
            return null;

        // Most urgent first; OrderByDescending is stable, so ties keep discovery order
        var ordered = sessions.OrderByDescending(s => s.EffectiveStatus).ToList();
        var top = ordered[0];

        var text = $"{KindLabel(top.Kind)} · {StatusLabel(top)}";
        if (ordered.Count > 1)
            text += $" +{ordered.Count - 1}";

        var details = string.Join(Environment.NewLine, ordered.Select(DescribeSession));
        return new AgentBadge(
            top.EffectiveStatus, text, details,
            // A BookFlow session unlisted by claude agents has no folder: its task names the project
            ProjectName(top.WorkingDirectory) ?? NullIfEmpty(top.Task?.Project), KindLabel(top.Kind), StatusLabel(top),
            top.Task?.Label, sessions.Any(s => s.Task?.HoldsBrowser == true));
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    /// <summary>Last folder of a working directory ("w:\00_DEV\BookAmPlus" → "BookAmPlus").</summary>
    internal static string? ProjectName(string? workingDirectory)
    {
        if (string.IsNullOrWhiteSpace(workingDirectory))
            return null;

        var name = System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(workingDirectory.Trim()));
        return string.IsNullOrEmpty(name) ? null : name;
    }

    /// <summary>
    /// Human-readable status, using what the author must do for a waiting BookFlow task and
    /// Claude's own reason for a waiting session.
    /// </summary>
    internal static string StatusLabel(AgentSession session) => session switch
    {
        { Task.IsWaiting: true } => string.IsNullOrWhiteSpace(session.Task.WaitingOn) ? "task waiting" : session.Task.WaitingOn,
        { Status: AgentStatus.Waiting } => string.IsNullOrWhiteSpace(session.WaitingFor) ? "needs input" : session.WaitingFor,
        { Status: AgentStatus.Busy } => "working",
        { Status: AgentStatus.Idle, BackgroundTasks: 1 } => "1 background task",
        { Status: AgentStatus.Idle, BackgroundTasks: > 1 } => $"{session.BackgroundTasks} background tasks",
        { Status: AgentStatus.Idle } => "idle",
        _ => "running",
    };

    private static string KindLabel(AgentKind kind) => kind switch
    {
        AgentKind.Claude => "Claude",
        AgentKind.OpenCode => "OpenCode",
        _ => kind.ToString(),
    };

    private static string DescribeSession(AgentSession session)
    {
        var line = $"{KindLabel(session.Kind)} · {StatusLabel(session)}";
        // A BookFlow session is named after its task: the task's title says more
        if (session.Task is { } task)
            line += $" — {task.Label}" + (task.HoldsBrowser ? " (Amazon browser)" : string.Empty);
        else if (!string.IsNullOrWhiteSpace(session.Name))
            line += $" — {session.Name}";
        if (!string.IsNullOrWhiteSpace(session.WorkingDirectory))
            line += $" ({session.WorkingDirectory})";
        return line;
    }
}
