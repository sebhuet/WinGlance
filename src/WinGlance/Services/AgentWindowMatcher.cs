using System.IO;
using WinGlance.Models;

namespace WinGlance.Services;

/// <summary>
/// Associates coding agent sessions with the tracked windows that host them.
/// </summary>
internal static class AgentWindowMatcher
{
    // Separators used in window titles ("file - Folder - Visual Studio Code")
    private static readonly string[] TitleSeparators = [" - ", " — ", " – ", " | "];

    private const string WorkspaceSuffix = " (Workspace)";

    /// <summary>
    /// Returns the badge of every window hosting at least one session, keyed by HWND.
    /// </summary>
    public static Dictionary<IntPtr, AgentBadge> Match(
        IReadOnlyList<TrackedWindow> windows,
        IReadOnlyList<AgentSession> sessions,
        ProcessTree tree)
    {
        var windowsByProcess = windows
            .Where(w => w.ProcessId != 0)
            .GroupBy(w => (int)w.ProcessId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var sessionsByWindow = new Dictionary<IntPtr, List<AgentSession>>();
        var windowsByHandle = windows.ToDictionary(w => w.Hwnd);
        var unassigned = new List<AgentSession>();
        foreach (var session in sessions)
        {
            var host = FindHostWindow(session, tree, windowsByProcess);
            if (host is null)
                unassigned.Add(session);
            else
                Assign(sessionsByWindow, host, session);
        }

        AssignByElimination(unassigned, tree, windowsByProcess, sessionsByWindow);
        AddSessionsSeenInTitles(windows, tree, sessionsByWindow);

        return sessionsByWindow.ToDictionary(
            kv => kv.Key,
            kv => AgentBadge.FromSessions(
                kv.Value.Select(s => s.Unlisted ? WithTitleStatus(s, windowsByHandle[kv.Key].Title) : s).ToList())!);
    }

    private static void Assign(Dictionary<IntPtr, List<AgentSession>> sessionsByWindow, TrackedWindow window, AgentSession session)
    {
        if (!sessionsByWindow.TryGetValue(window.Hwnd, out var hosted))
            sessionsByWindow[window.Hwnd] = hosted = [];
        hosted.Add(session);
    }

    /// <summary>
    /// Gives a session that <c>claude agents</c> does not list (known from BookFlow only) the one
    /// window of its Windows Terminal process that no session claimed, when exactly one such
    /// session and one such window remain. Its title cannot name it yet: before the user answers
    /// Claude Code's startup prompt (trust this folder), the window is only titled "claude".
    /// </summary>
    private static void AssignByElimination(
        List<AgentSession> unassigned,
        ProcessTree tree,
        IReadOnlyDictionary<int, List<TrackedWindow>> windowsByProcess,
        Dictionary<IntPtr, List<AgentSession>> sessionsByWindow)
    {
        var byProcess = unassigned
            .Where(s => s.Unlisted)
            .Select(s => (Session: s, Process: FindHostProcess(s, tree, windowsByProcess)))
            .Where(x => x.Process is not null)
            .GroupBy(x => x.Process!.Value);

        foreach (var group in byProcess)
        {
            var free = windowsByProcess[group.Key].Where(w => !sessionsByWindow.ContainsKey(w.Hwnd)).ToList();
            if (free.Count == 1 && group.Count() == 1)
                Assign(sessionsByWindow, free[0], group.First().Session);
        }
    }

    /// <summary>
    /// Gives a badge to each window still without session whose title is one Claude Code sets
    /// (a bare "claude", or a status glyph and a name) while its process runs a claude.exe.
    /// Neither <c>claude agents</c> nor BookFlow is needed: a session waiting on its startup
    /// prompt is never listed, and with several such windows in one Windows Terminal process
    /// nothing else tells them apart (observed 2026-11-21: eight at once).
    /// </summary>
    private static void AddSessionsSeenInTitles(
        IReadOnlyList<TrackedWindow> windows,
        ProcessTree tree,
        Dictionary<IntPtr, List<AgentSession>> sessionsByWindow)
    {
        var hostsOfClaude = tree.Processes
            .Where(p => p.ExeName.Equals("claude.exe", StringComparison.OrdinalIgnoreCase))
            .SelectMany(p => tree.GetLineage(p.ProcessId).Skip(1))
            .ToHashSet();

        foreach (var window in windows)
        {
            if (sessionsByWindow.ContainsKey(window.Hwnd)
                || !hostsOfClaude.Contains((int)window.ProcessId)
                || !IsClaudeTitle(window.Title))
                continue;

            var seen = new AgentSession(
                AgentKind.Claude, (int)window.ProcessId, null, AgentStatus.Running,
                Name: StripStatusGlyph(window.Title), Unlisted: true);
            Assign(sessionsByWindow, window, seen);
        }
    }

    /// <summary>True for a title Claude Code sets: "claude" alone, or a spinner or "✳" glyph first.</summary>
    internal static bool IsClaudeTitle(string title)
    {
        var text = title.Trim();
        return text.Equals("claude", StringComparison.OrdinalIgnoreCase)
            || (text.Length > 1 && IsStatusGlyph(text[0]));
    }

    private static bool IsStatusGlyph(char c) =>
        c is '✳' or '◐' or '◑' or '◒' or '◓' or (>= '⠀' and <= '⣿');

    /// <summary>The nearest process of the session's lineage that owns tracked windows, or null.</summary>
    private static int? FindHostProcess(
        AgentSession session,
        ProcessTree tree,
        IReadOnlyDictionary<int, List<TrackedWindow>> windowsByProcess)
    {
        foreach (var processId in tree.GetLineage(session.ProcessId))
        {
            if (windowsByProcess.ContainsKey(processId))
                return processId;
        }

        return null;
    }

    /// <summary>
    /// Status of a session <c>claude agents</c> does not list, read from the title Claude Code
    /// gives its terminal: a spinner glyph ("◐ name") while it works, "✳ name" once its turn is over,
    /// and only "claude" while a startup prompt (trust this folder) waits for the user. Any other
    /// title leaves the status unknown ("running").
    /// </summary>
    internal static AgentSession WithTitleStatus(AgentSession session, string title)
    {
        var text = title.Trim();
        if (text.Equals("claude", StringComparison.OrdinalIgnoreCase))
            return session with { Status = AgentStatus.Waiting, WaitingFor = "startup prompt" };
        if (text.Length == 0)
            return session;

        return text[0] switch
        {
            '✳' => session with { Status = AgentStatus.Idle },
            '◐' or '◑' or '◒' or '◓' or (>= '⠀' and <= '⣿') => session with { Status = AgentStatus.Busy },
            _ => session,
        };
    }

    /// <summary>
    /// Walks the session's process lineage up to the first process owning a tracked window.
    /// When several windows share that process (one VS Code or Windows Terminal process serves
    /// all its windows), the window titled after the session's name is taken first, then the
    /// session's working directory is matched against their titles; an unresolved tie leaves
    /// the session unassigned rather than guessing.
    /// </summary>
    internal static TrackedWindow? FindHostWindow(
        AgentSession session,
        ProcessTree tree,
        IReadOnlyDictionary<int, List<TrackedWindow>> windowsByProcess)
    {
        foreach (var processId in tree.GetLineage(session.ProcessId))
        {
            if (!windowsByProcess.TryGetValue(processId, out var candidates))
                continue;

            return candidates.Count == 1
                ? candidates[0]
                : PickBySessionName(candidates, session.Name)
                    ?? PickByWorkingDirectory(candidates, session.WorkingDirectory);
        }

        return null;
    }

    /// <summary>
    /// Returns the only window whose title is the session's name, or null when none or several are.
    /// Claude Code titles its terminal with the session name behind a status glyph
    /// ("✳ BookPublish BookPublish-43", "◐ …"), whereas the title of a terminal tab names no folder:
    /// this tells apart the Windows Terminal windows that BookFlow opens, one per session, all in
    /// one WindowsTerminal process. A tab shows in its window's title only while it is the active one.
    /// </summary>
    internal static TrackedWindow? PickBySessionName(IReadOnlyList<TrackedWindow> candidates, string? sessionName)
    {
        var name = sessionName?.Trim();
        if (string.IsNullOrEmpty(name))
            return null;

        var matches = candidates
            .Where(w => StripStatusGlyph(w.Title).Equals(name, StringComparison.OrdinalIgnoreCase))
            .Take(2)
            .ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    /// <summary>Drops what precedes the first letter or digit: Claude Code's status glyph and its space.</summary>
    private static string StripStatusGlyph(string title)
    {
        var start = 0;
        while (start < title.Length && !char.IsLetterOrDigit(title[start]))
            start++;
        return title[start..].TrimEnd();
    }

    /// <summary>
    /// Returns the window whose title best designates the directory, or null on no match or a tie.
    /// </summary>
    internal static TrackedWindow? PickByWorkingDirectory(
        IReadOnlyList<TrackedWindow> candidates,
        string? workingDirectory)
    {
        if (string.IsNullOrWhiteSpace(workingDirectory))
            return null;

        TrackedWindow? best = null;
        var bestScore = 0;
        var isTie = false;

        foreach (var window in candidates)
        {
            var score = ScoreTitle(window.Title, workingDirectory);
            if (score > bestScore)
            {
                best = window;
                bestScore = score;
                isTie = false;
            }
            else if (score == bestScore && score > 0)
            {
                isTie = true;
            }
        }

        return isTie ? null : best;
    }

    /// <summary>
    /// Scores how well a window title designates a directory. The full path scores highest
    /// (terminal titles often show it), then the folder name as a title segment (VS Code shows
    /// "file - Folder - Visual Studio Code"); parent folders score lower, so that an agent
    /// started in a subfolder still finds its workspace window. 0 means no match.
    /// </summary>
    internal static int ScoreTitle(string title, string workingDirectory)
    {
        var path = Path.TrimEndingDirectorySeparator(workingDirectory.Trim());
        if (path.Length == 0 || string.IsNullOrWhiteSpace(title))
            return 0;

        if (ContainsPath(title, path))
            return 1000;

        var segments = title
            .Split(TitleSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(NormalizeTitleSegment)
            .ToList();

        var folders = path.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);

        // From the leaf folder up; index 0 (drive or UNC server) never names a project
        for (int i = folders.Length - 1, depth = 0; i >= 1; i--, depth++)
        {
            if (ContainsRun(segments, folders[i]))
                return Math.Max(100 - (depth * 10), 1);
        }

        return 0;
    }

    /// <summary>
    /// True if the folder name equals one title segment or, when it holds a separator itself
    /// ("Padirac - Gouffre"), a run of consecutive segments.
    /// </summary>
    private static bool ContainsRun(List<string> segments, string folder)
    {
        var parts = folder.Split(TitleSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (var start = 0; parts.Length > 0 && start <= segments.Count - parts.Length; start++)
        {
            if (parts.Select((part, k) => segments[start + k].Equals(part, StringComparison.OrdinalIgnoreCase)).All(equal => equal))
                return true;
        }

        return false;
    }

    /// <summary>
    /// True if the title contains the path followed by a boundary, so that "C:\proj"
    /// does not match a title showing "C:\project".
    /// </summary>
    private static bool ContainsPath(string title, string path)
    {
        var index = title.IndexOf(path, StringComparison.OrdinalIgnoreCase);
        while (index >= 0)
        {
            var end = index + path.Length;
            if (end == title.Length || !IsPathNameChar(title[end]))
                return true;
            index = title.IndexOf(path, index + 1, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    private static bool IsPathNameChar(char c) => char.IsLetterOrDigit(c) || c is '-' or '_' or '.';

    /// <summary>Strips VS Code decorations: the unsaved-changes dot and the "(Workspace)" suffix.</summary>
    private static string NormalizeTitleSegment(string segment)
    {
        var normalized = segment.TrimStart('●', ' ');
        return normalized.EndsWith(WorkspaceSuffix, StringComparison.OrdinalIgnoreCase)
            ? normalized[..^WorkspaceSuffix.Length]
            : normalized;
    }
}
