namespace WinGlance.Models;

/// <summary>
/// The BookTasks task a BookFlow session works on, as listed by
/// <c>python -m bookflow sessions --json</c>.
/// </summary>
/// <param name="Project">Project the session runs in (e.g. "BookPublish").</param>
/// <param name="Id">Task id (e.g. "BookPublish-36").</param>
/// <param name="Title">Task title (e.g. "cozy.t1 fr e3 : push"); may be empty.</param>
/// <param name="Status">BookTasks status, in French: "à faire", "en cours", "en attente", "faite", "abandonnée".</param>
/// <param name="WaitingOn">What the author must do while the task waits (OTP, CAPTCHA…); may be empty.</param>
/// <param name="HoldsBrowser">True when the session holds the shared Amazon browser.</param>
internal sealed record BookFlowTask(
    string Project,
    string Id,
    string Title,
    string Status,
    string WaitingOn,
    bool HoldsBrowser)
{
    /// <summary>The task waits for the author: its session needs the user.</summary>
    public bool IsWaiting => Status.Equals("en attente", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The task is over ("faite", "abandonnée"): BookFlow is closing its tab, the session
    /// no longer deserves a badge nor a "finished" notification.
    /// </summary>
    public bool IsOver =>
        Status.Equals("faite", StringComparison.OrdinalIgnoreCase)
        || Status.Equals("abandonnée", StringComparison.OrdinalIgnoreCase);

    /// <summary>Text shown under the thumbnail, e.g. "BookPublish-36 · cozy.t1 fr e3 : push".</summary>
    public string Label => string.IsNullOrWhiteSpace(Title) ? Id : $"{Id} · {Title}";
}

/// <summary>
/// One entry of <c>python -m bookflow sessions --json</c>: a Claude session BookFlow opened on a task.
/// </summary>
/// <param name="Name">Claude session name, <c>"&lt;Project&gt; &lt;Task&gt;"</c>.</param>
/// <param name="SessionId">Claude session id, the same as in <c>claude agents --json</c>; may be null.</param>
/// <param name="Task">The task of the session.</param>
/// <param name="HostProcessId">
/// PID of the BookFlow host running in the Windows Terminal window (<c>claude</c> is its child), or null.
/// </param>
internal sealed record BookFlowSession(string Name, string? SessionId, BookFlowTask Task, int? HostProcessId = null);
