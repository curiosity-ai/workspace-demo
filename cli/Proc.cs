using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace McpDemo.Cli;

/// <summary>
/// Runs external tools (dotnet, docker, curiosity-cli, h5) and resolves
/// executables on <c>PATH</c>. Replaces the <c>require_command</c> /
/// <c>Assert-Command</c> helpers from the shell scripts.
/// </summary>
internal static class Proc
{
    private static readonly bool IsWindows =
        RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    /// <summary>Locates <paramref name="command"/> on PATH, or returns null.</summary>
    public static string? Which(string command)
    {
        // Absolute/relative path with extension that already exists.
        if (command.Contains(Path.DirectorySeparatorChar) ||
            command.Contains(Path.AltDirectorySeparatorChar))
        {
            return File.Exists(command) ? command : null;
        }

        var pathExt = IsWindows
            ? (Environment.GetEnvironmentVariable("PATHEXT") ?? ".EXE;.CMD;.BAT;.COM")
                .Split(';', StringSplitOptions.RemoveEmptyEntries)
            : new[] { string.Empty };

        var pathDirs = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);

        foreach (var dir in pathDirs)
        {
            foreach (var ext in pathExt)
            {
                var candidate = Path.Combine(dir, command + ext);
                if (File.Exists(candidate))
                    return candidate;
            }
        }
        return null;
    }

    /// <summary>Throws a <see cref="CliException"/> with <paramref name="hint"/> if missing.</summary>
    public static void Require(string command, string hint)
    {
        if (Which(command) is null)
            throw new CliException($"Missing required command: {command}\n{hint}");
    }

    /// <summary>
    /// Runs a command with stdio inherited (output streams live to the console).
    /// Throws <see cref="CliException"/> on a non-zero exit code.
    /// </summary>
    public static void Run(string fileName, params string[] args)
        => Run(fileName, args, workingDir: null);

    public static void Run(string fileName, IEnumerable<string> args, string? workingDir)
    {
        Out.Command(Describe(fileName, args, workingDir));
        var exit = RunRaw(fileName, args, workingDir, out _, capture: false);
        if (exit != 0)
            throw new CliException($"Command failed ({exit}): {Describe(fileName, args, workingDir: null)}");
    }

    /// <summary>
    /// Renders a command line for logging, with token values redacted: the value
    /// after <c>-t</c>/<c>--token</c>, and the value part of <c>NAME=VALUE</c> args
    /// whose name mentions TOKEN (docker <c>-e</c> pairs).
    /// </summary>
    private static string Describe(string fileName, IEnumerable<string> args, string? workingDir)
    {
        var shown = new List<string> { Path.GetFileName(fileName) };
        var redactNext = false;
        foreach (var arg in args)
        {
            if (redactNext)
            {
                shown.Add("<redacted>");
                redactNext = false;
                continue;
            }

            redactNext = arg is "-t" or "--token";

            var eq = arg.IndexOf('=');
            if (eq > 0 && arg.AsSpan(0, eq).Contains("TOKEN", StringComparison.OrdinalIgnoreCase))
                shown.Add(arg[..(eq + 1)] + "<redacted>");
            else
                shown.Add(arg.Contains(' ') ? $"\"{arg}\"" : arg);
        }

        var line = string.Join(' ', shown);
        return workingDir is null ? line : $"{line}  (in {workingDir})";
    }

    /// <summary>
    /// Starts a long-running process (e.g. the native workspace) in the background and
    /// returns immediately without waiting for it to exit. Output is redirected to
    /// <paramref name="logFilePath"/> and <paramref name="env"/> values are set on the
    /// child's environment. The process is detached from the CLI's stdio so it keeps
    /// running after the CLI exits — the workspace equivalent of <c>docker run -d</c>.
    /// </summary>
    public static Process StartDetached(
        string fileName, IEnumerable<string> args, string workingDir,
        IDictionary<string, string> env, string logFilePath)
    {
        var resolved = Which(fileName) ?? fileName;
        var argList = new List<string>(args);

        var psi = new ProcessStartInfo
        {
            UseShellExecute = false,
            WorkingDirectory = workingDir,
        };
        foreach (var kv in env)
            psi.Environment[kv.Key] = kv.Value;

        if (IsWindows)
        {
            // cmd waits on the child; redirect its combined output to the log file.
            psi.FileName = "cmd.exe";
            var inner = $"\"{resolved}\" {string.Join(' ', QuoteWindows(argList))} > \"{logFilePath}\" 2>&1";
            psi.Arguments = $"/c \"{inner}\"";
            psi.CreateNoWindow = true;
        }
        else
        {
            // exec replaces the shell with the target so the returned Process IS the
            // workspace; output goes to the log file and stdin is detached (< /dev/null),
            // so the orphaned process survives the CLI exiting.
            psi.FileName = "/bin/sh";
            psi.ArgumentList.Add("-c");
            psi.ArgumentList.Add($"exec \"$0\" \"$@\" > {SingleQuote(logFilePath)} 2>&1 < /dev/null");
            psi.ArgumentList.Add(resolved);
            foreach (var a in argList)
                psi.ArgumentList.Add(a);
        }

        Out.Command($"{Path.GetFileName(fileName)} {string.Join(' ', argList)}  (in {workingDir}, logs -> {logFilePath})");
        try
        {
            var process = new Process { StartInfo = psi };
            process.Start();
            return process;
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new CliException($"Could not start '{fileName}': {ex.Message}");
        }
    }

    private static string SingleQuote(string s) => "'" + s.Replace("'", "'\\''") + "'";

    private static IEnumerable<string> QuoteWindows(IEnumerable<string> args)
    {
        foreach (var a in args)
            yield return a.Contains(' ') ? $"\"{a}\"" : a;
    }

    /// <summary>
    /// Runs a command capturing stdout. Returns the exit code and trimmed output.
    /// Used for short docker queries (ps, inspect).
    /// </summary>
    public static (int ExitCode, string Output) Capture(string fileName, params string[] args)
    {
        var exit = RunRaw(fileName, args, workingDir: null, out var output, capture: true);
        return (exit, output.Trim());
    }

    private static int RunRaw(
        string fileName, IEnumerable<string> args, string? workingDir,
        out string captured, bool capture)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardOutput = capture,
            RedirectStandardError = capture,
            WorkingDirectory = workingDir ?? Repo.RootDir,
        };
        foreach (var a in args)
            psi.ArgumentList.Add(a);

        using var process = new Process { StartInfo = psi };

        var sb = capture ? new StringBuilder() : null;
        if (capture)
        {
            process.OutputDataReceived += (_, e) => { if (e.Data != null) sb!.AppendLine(e.Data); };
            process.ErrorDataReceived += (_, e) => { if (e.Data != null) Console.Error.WriteLine(e.Data); };
        }

        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new CliException($"Could not start '{fileName}': {ex.Message}");
        }

        if (capture)
        {
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }

        process.WaitForExit();
        captured = sb?.ToString() ?? string.Empty;
        return process.ExitCode;
    }
}
