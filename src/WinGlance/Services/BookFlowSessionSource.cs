using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using WinGlance.Models;

namespace WinGlance.Services;

/// <summary>
/// Lists the Claude sessions BookFlow opened on BookTasks tasks, with
/// <c>python -m bookflow sessions --json</c> run from the BookFlow folder: the interface BookFlow
/// keeps for WinGlance. Its <c>.tmp/sessions/</c> files are deliberately not read: they are not
/// a stable interface.
/// </summary>
internal sealed partial class BookFlowSessionSource
{
    /// <summary>Folder of BookFlow on the author's machines.</summary>
    public const string DefaultFolder = @"D:\00SB\Books\Prod\BookFlow";

    private readonly string? _executable;
    private readonly string _arguments;
    private readonly TimeSpan _timeout;

    /// <summary>
    /// Creates a source that runs BookFlow from <paramref name="folder"/>, with the Python of
    /// its <c>.venv</c> when there is one, otherwise <c>python</c> from PATH.
    /// </summary>
    public BookFlowSessionSource(string folder)
        : this(folder, executable: null, "-m bookflow sessions --json", TimeSpan.FromSeconds(60))
    {
    }

    /// <summary>Creates a source with a given command and timeout (tests).</summary>
    internal BookFlowSessionSource(string folder, string? executable, string arguments, TimeSpan timeout)
    {
        Folder = folder;
        _executable = executable;
        _arguments = arguments;
        _timeout = timeout;
    }

    /// <summary>BookFlow folder the command runs from.</summary>
    public string Folder { get; }

    /// <summary>
    /// True if a Claude session name has the form BookFlow gives it, <c>"&lt;Project&gt; &lt;Task&gt;"</c>
    /// (e.g. "BookPublish BookPublish-36"). Running Python is skipped while no session has such a name.
    /// </summary>
    public static bool MayBeBookFlowSession(string? name) =>
        name is not null && SessionNamePattern().IsMatch(name);

    /// <summary>
    /// True if a BookFlow host may be running: a Python process started by Windows Terminal itself
    /// (BookFlow opens its window with <c>wt</c> on <c>python bookflow/host.py</c>). Covers the
    /// sessions <c>claude agents</c> does not list, whose name WinGlance never sees.
    /// </summary>
    public static bool MayHostBookFlow(ProcessTree tree)
    {
        var terminals = tree.Processes
            .Where(p => p.ExeName.Equals("WindowsTerminal.exe", StringComparison.OrdinalIgnoreCase))
            .Select(p => p.ProcessId)
            .ToHashSet();
        return terminals.Count > 0 && tree.Processes.Any(p =>
            terminals.Contains(p.ParentProcessId)
            && (p.ExeName.Equals("python.exe", StringComparison.OrdinalIgnoreCase)
                || p.ExeName.Equals("pythonw.exe", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>
    /// Runs BookFlow and returns its open sessions, or an empty list when the folder is absent,
    /// or when the command fails or does not answer within the timeout.
    /// </summary>
    public List<BookFlowSession> GetSessions()
    {
        if (!Directory.Exists(Folder))
            return [];

        var output = Run();
        return output is null ? [] : Parse(output);
    }

    /// <summary>
    /// Attaches its BookFlow task to each Claude session listed by BookFlow, matched by session
    /// id, then by the BookFlow host among the Claude process's ancestors (BookFlow keeps the
    /// first id when a failed resume makes the host start a new session), then by name when
    /// BookFlow gives no id. Sessions whose task is over are removed:
    /// BookFlow is closing their window, and their end is not news for the user.
    /// A BookFlow session that <c>claude agents</c> does not list becomes a session of its own,
    /// found from the host's PID, whose status comes from the task alone ("running", or waiting
    /// when the task is <c>en attente</c>): Claude's own state is then unknown.
    /// </summary>
    public static List<AgentSession> Attach(
        IEnumerable<AgentSession> sessions,
        IReadOnlyList<BookFlowSession> bookFlow,
        ProcessTree? tree = null)
    {
        var result = new List<AgentSession>();
        var matched = new HashSet<BookFlowSession>(ReferenceEqualityComparer.Instance);
        foreach (var session in sessions)
        {
            var match = session.Kind != AgentKind.Claude ? null : FindMatch(session, bookFlow, tree);
            if (match is null)
            {
                result.Add(session);
                continue;
            }

            matched.Add(match);
            if (!match.Task.IsOver)
                result.Add(session with { Task = match.Task });
        }

        foreach (var unlisted in bookFlow)
        {
            if (matched.Contains(unlisted) || unlisted.Task.IsOver || unlisted.HostProcessId is not { } hostPid)
                continue;

            result.Add(new AgentSession(
                AgentKind.Claude, hostPid, WorkingDirectory: null, AgentStatus.Running,
                Name: unlisted.Name, SessionId: unlisted.SessionId, Task: unlisted.Task, Unlisted: true));
        }

        return result;
    }

    private static BookFlowSession? FindMatch(AgentSession session, IReadOnlyList<BookFlowSession> bookFlow, ProcessTree? tree)
    {
        if (!string.IsNullOrEmpty(session.SessionId))
        {
            var byId = bookFlow.FirstOrDefault(b =>
                string.Equals(b.SessionId, session.SessionId, StringComparison.OrdinalIgnoreCase));
            if (byId is not null)
                return byId;
        }

        // The host runs claude: a Claude process under a host is that host's session, whatever its id
        if (tree is not null)
        {
            var ancestors = tree.GetLineage(session.ProcessId).Skip(1).ToHashSet();
            var byHost = bookFlow.FirstOrDefault(b => b.HostProcessId is { } host && ancestors.Contains(host));
            if (byHost is not null)
                return byHost;
        }

        // By name only for an entry without id: an id that differs is another session of the same name
        return string.IsNullOrEmpty(session.Name)
            ? null
            : bookFlow.FirstOrDefault(b => string.IsNullOrEmpty(b.SessionId) && b.Name == session.Name);
    }

    /// <summary>
    /// Parses the JSON array printed by <c>bookflow sessions --json</c>. Entries without a task
    /// are skipped; other missing fields read as empty.
    /// </summary>
    internal static List<BookFlowSession> Parse(string json)
    {
        var sessions = new List<BookFlowSession>();

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
                return sessions;

            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object || GetString(item, "task") is not { Length: > 0 } taskId)
                    continue;

                var project = GetString(item, "project") ?? string.Empty;
                var task = new BookFlowTask(
                    project,
                    taskId,
                    GetString(item, "title") ?? string.Empty,
                    GetString(item, "status") ?? string.Empty,
                    GetString(item, "waitingOn") ?? string.Empty,
                    item.TryGetProperty("browser", out var browser) && browser.ValueKind == JsonValueKind.True);

                sessions.Add(new BookFlowSession(
                    GetString(item, "name") ?? $"{project} {taskId}",
                    GetString(item, "sessionId"),
                    task,
                    item.TryGetProperty("pid", out var pid) && pid.ValueKind == JsonValueKind.Number
                        && pid.TryGetInt32(out var hostPid) && hostPid > 0
                        ? hostPid
                        : null));
            }
        }
        catch (JsonException)
        {
            // Unexpected output (Python traceback, older BookFlow): no sessions
        }

        return sessions;
    }

    private static string? GetString(JsonElement item, string propertyName) =>
        item.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>The Python of BookFlow's virtual environment when there is one, else python from PATH.</summary>
    private string FindPython()
    {
        var venv = Path.Combine(Folder, ".venv", "Scripts", "python.exe");
        return File.Exists(venv) ? venv : "python";
    }

    private string? Run()
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = _executable ?? FindPython(),
            Arguments = _arguments,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            WorkingDirectory = Folder,
        };
        // BookFlow prints accented task titles: without this, Python writes them in the ANSI code page
        startInfo.Environment["PYTHONUTF8"] = "1";
        startInfo.Environment["PYTHONIOENCODING"] = "utf-8";

        try
        {
            using var process = Process.Start(startInfo);
            if (process is null)
                return null;

            process.StandardInput.Close(); // never block on a prompt
            var stdout = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync(); // drained so a full pipe cannot stall Python

            if (!process.WaitForExit(_timeout))
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(1000); // Kill only starts the end: let the process release its folder
                Log.Warning($"BookFlow did not list its sessions within {_timeout.TotalSeconds:0.#} s");
                return null;
            }

            // The read is bounded too: a child process inheriting the pipe would keep it open
            return process.ExitCode == 0 && stdout.Wait(_timeout) ? stdout.Result : null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            Log.Warning("BookFlow sessions could not be listed", ex);
            return null;
        }
    }

    // "<Project> <Task>": two words, the task id holding a dash ("BookPublish BookPublish-36")
    [GeneratedRegex(@"^\S+ \S+-\S+$")]
    private static partial Regex SessionNamePattern();
}
