using System.Diagnostics;
using WinGlance.Models;

namespace WinGlance.Services;

/// <summary>
/// Discovers running coding agents (Claude Code, OpenCode) and maps them to tracked windows.
/// Discovery spawns <c>claude agents --json</c>, so it runs in the background at its own,
/// slower cadence; mapping the latest discovery onto windows is cheap and runs on every poll.
/// </summary>
internal sealed class AgentMonitor
{
    private readonly ClaudeAgentSource _claude;
    private readonly OpenCodeAgentSource _openCode = new();
    private readonly TimeSpan _refreshInterval;

    /// <summary>
    /// Least delay between two BookFlow listings: one takes about 3.5 s (Python, then BookTasks
    /// for each task), too much for every discovery. Claude sessions keep their own cadence.
    /// </summary>
    internal static readonly TimeSpan BookFlowInterval = TimeSpan.FromSeconds(15);

    private BookFlowSessionSource? _bookFlow;
    private Discovery? _discovery;

    // Last answer of claude agents; only touched by Refresh, one at a time
    private List<AgentSession> _lastClaudeSessions = [];

    // Last BookFlow listing and the source it came from, written by the background listing
    private volatile BookFlowListing? _bookFlowListing;
    private long _bookFlowStartedAt;
    private int _isListingBookFlow;
    private long _lastRefreshTimestamp;
    private int _isRefreshing;

    /// <summary>
    /// Creates a monitor that looks for the claude CLI on PATH and for account profiles in <c>~/.claude-profiles</c>.
    /// </summary>
    /// <param name="refreshIntervalMs">Delay between two discoveries, clamped to 1–60 s.</param>
    public AgentMonitor(int refreshIntervalMs)
        : this(refreshIntervalMs, new ClaudeAgentSource(ClaudeAgentSource.FindExecutable(), ClaudeAgentSource.DefaultProfilesRoot))
    {
    }

    /// <summary>Creates a monitor on a given Claude agent source; the public constructor looks for the claude CLI on PATH.</summary>
    internal AgentMonitor(int refreshIntervalMs, ClaudeAgentSource claude)
    {
        _claude = claude;
        _refreshInterval = TimeSpan.FromMilliseconds(Math.Clamp(refreshIntervalMs, 1000, 60000));
    }

    /// <summary>Delay between two discoveries.</summary>
    public TimeSpan RefreshInterval => _refreshInterval;

    /// <summary>
    /// Source of the tasks of BookFlow sessions, or null to leave Claude sessions as they are.
    /// Can be changed at any time; used from the next discovery on.
    /// </summary>
    public BookFlowSessionSource? BookFlow
    {
        get => Volatile.Read(ref _bookFlow);
        set => Volatile.Write(ref _bookFlow, value);
    }

    /// <summary>
    /// Creates the monitor described by the settings, with the BookFlow source when it is enabled.
    /// </summary>
    public static AgentMonitor Create(AgentDetectionConfig config) => new(config.RefreshIntervalMs)
    {
        BookFlow = config.BookFlowEnabled ? new BookFlowSessionSource(config.BookFlowFolder) : null,
    };

    /// <summary>
    /// Returns the agent badge of each window hosting a session, keyed by HWND.
    /// Starts a background discovery when the last one is older than the refresh interval;
    /// its result is used from the next call on. Safe to call from any thread.
    /// </summary>
    public Dictionary<IntPtr, AgentBadge> GetBadges(IReadOnlyList<TrackedWindow> windows)
    {
        StartRefreshIfDue();

        var discovery = Volatile.Read(ref _discovery);
        return discovery is null
            ? []
            : AgentWindowMatcher.Match(windows, discovery.Sessions, discovery.Tree);
    }

    private void StartRefreshIfDue()
    {
        var last = Volatile.Read(ref _lastRefreshTimestamp);
        if (last != 0 && Stopwatch.GetElapsedTime(last) < _refreshInterval)
            return;

        // Only one discovery at a time, even if polls overlap
        if (Interlocked.CompareExchange(ref _isRefreshing, 1, 0) != 0)
            return;

        _ = Task.Run(Refresh);
    }

    private void Refresh()
    {
        try
        {
            var tree = ProcessTree.Capture();
            var sessions = new List<AgentSession>();

            // Spawning the CLI is skipped while no claude.exe runs; an npm install runs as
            // node.exe, so it is always queried
            if (_claude.IsScriptShim
                || tree.Processes.Any(p => p.ExeName.Equals("claude.exe", StringComparison.OrdinalIgnoreCase)))
            {
                // A CLI that failed or was too slow says nothing: keep the last sessions rather than
                // drop every badge until the next discovery (seen with a dozen sessions open)
                var listed = _claude.TryGetSessions() ?? _lastClaudeSessions;
                _lastClaudeSessions = listed;

                // "idle" only means the turn ended: count the commands still running in the background
                sessions.AddRange(listed.Select(session => session.Status == AgentStatus.Idle
                    ? session with { BackgroundTasks = ClaudeToolShells.CountRunning(tree, session.ProcessId) }
                    : session));
            }
            else
            {
                _lastClaudeSessions = [];
            }

            sessions.AddRange(_openCode.GetSessions(tree));
            sessions = AttachBookFlowTasks(sessions, tree);
            Volatile.Write(ref _discovery, new Discovery(tree, sessions));
        }
        finally
        {
            // On failure the previous discovery stays in use until the next interval
            Volatile.Write(ref _lastRefreshTimestamp, Stopwatch.GetTimestamp());
            Volatile.Write(ref _isRefreshing, 0);
        }
    }

    /// <summary>
    /// Gives BookFlow sessions their task, and a badge to those <c>claude agents</c> does not list.
    /// Python runs only while a Claude session bears a BookFlow name or a BookFlow host may run,
    /// and in the same discovery as <c>claude agents</c>, so that a session whose task was just
    /// closed never shows as "finished" in between.
    /// </summary>
    private List<AgentSession> AttachBookFlowTasks(List<AgentSession> sessions, ProcessTree tree)
    {
        var bookFlow = BookFlow;
        if (bookFlow is null
            || (!sessions.Any(s => BookFlowSessionSource.MayBeBookFlowSession(s.Name))
                && !BookFlowSessionSource.MayHostBookFlow(tree)))
            return sessions;

        return BookFlowSessionSource.Attach(sessions, ListBookFlowSessions(bookFlow), tree);
    }

    /// <summary>
    /// The last BookFlow listing of this source. A new one starts in the background when the last
    /// started more than <see cref="BookFlowInterval"/> ago: with a dozen sessions a listing takes
    /// over 10 s, and Claude badges must not wait for it. Empty until the first listing ends, and
    /// after the source changed (settings) until its own first listing ends.
    /// </summary>
    private List<BookFlowSession> ListBookFlowSessions(BookFlowSessionSource bookFlow)
    {
        var last = _bookFlowListing;
        var started = Volatile.Read(ref _bookFlowStartedAt);
        var due = last is null || !ReferenceEquals(last.Source, bookFlow)
            || started == 0 || Stopwatch.GetElapsedTime(started) >= BookFlowInterval;
        if (due && Interlocked.CompareExchange(ref _isListingBookFlow, 1, 0) == 0)
        {
            Volatile.Write(ref _bookFlowStartedAt, Stopwatch.GetTimestamp());
            _ = Task.Run(() =>
            {
                try
                {
                    _bookFlowListing = new BookFlowListing(bookFlow, bookFlow.GetSessions());
                }
                finally
                {
                    Volatile.Write(ref _isListingBookFlow, 0);
                }
            });
        }

        return last is not null && ReferenceEquals(last.Source, bookFlow) ? last.Sessions : [];
    }

    private sealed record BookFlowListing(BookFlowSessionSource Source, List<BookFlowSession> Sessions);

    private sealed record Discovery(ProcessTree Tree, List<AgentSession> Sessions);
}
