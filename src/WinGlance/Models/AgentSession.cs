namespace WinGlance.Models;

/// <summary>
/// Coding agent tool that runs a session.
/// </summary>
internal enum AgentKind
{
    Claude,
    OpenCode,
}

/// <summary>
/// Live state of a coding agent session. Values are ordered by urgency: when several
/// sessions share a window, the highest value is the one shown.
/// </summary>
public enum AgentStatus
{
    /// <summary>The turn is finished; the agent waits for the next prompt.</summary>
    Idle,

    /// <summary>The process is alive but reports no state (OpenCode).</summary>
    Running,

    /// <summary>A turn is in progress.</summary>
    Busy,

    /// <summary>Blocked on the user: permission prompt, question, open dialog.</summary>
    Waiting,
}

/// <summary>
/// A coding agent session discovered on the machine.
/// </summary>
/// <param name="Kind">Tool that runs the session.</param>
/// <param name="ProcessId">PID of the agent process, used to find the window hosting it.</param>
/// <param name="WorkingDirectory">Directory the agent works in; tells apart windows that share one process.</param>
/// <param name="Status">Live state of the session.</param>
/// <param name="WaitingFor">What a waiting session needs, e.g. "permission prompt" (Claude only).</param>
/// <param name="Name">Session display name (Claude only).</param>
/// <param name="BackgroundTasks">
/// Commands the session's tools still run after its turn ended (Claude only, counted while idle).
/// </param>
/// <param name="SessionId">Claude session id, which ties the session to a BookFlow task (Claude only).</param>
/// <param name="Task">The BookTasks task of a session opened by BookFlow, or null.</param>
/// <param name="Unlisted">
/// Known from BookFlow only, <c>claude agents</c> does not list it (yet): its PID is the BookFlow
/// host's, and its status is read from its window title once its window is found.
/// </param>
internal sealed record AgentSession(
    AgentKind Kind,
    int ProcessId,
    string? WorkingDirectory,
    AgentStatus Status,
    string? WaitingFor = null,
    string? Name = null,
    int BackgroundTasks = 0,
    string? SessionId = null,
    BookFlowTask? Task = null,
    bool Unlisted = false)
{
    /// <summary>
    /// Status as shown to the user: a session whose BookFlow task waits for the author waits
    /// on the user, whatever Claude reports; an idle session whose background commands still
    /// run is not idle from the user's point of view, it is working.
    /// </summary>
    public AgentStatus EffectiveStatus => this switch
    {
        { Task.IsWaiting: true } => AgentStatus.Waiting,
        { Status: AgentStatus.Idle, BackgroundTasks: > 0 } => AgentStatus.Busy,
        _ => Status,
    };
}
