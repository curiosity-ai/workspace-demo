using System;

namespace McpDemo.Cli;

/// <summary>
/// Thrown for expected, user-facing failures (missing token, unreachable
/// workspace, …). <see cref="Program"/> prints the message and exits with code 1
/// instead of dumping a stack trace.
/// </summary>
internal sealed class CliException : Exception
{
    public CliException(string message) : base(message) { }
}

/// <summary>Small console helpers for consistent, readable CLI output.</summary>
internal static class Out
{
    public static void Step(string message) => Console.WriteLine(message);

    /// <summary>Echoes an external command before it runs, shell-style.</summary>
    public static void Command(string message) => Console.WriteLine($"$ {message}");

    public static void Info(string message) => Console.WriteLine(message);

    public static void Skip(string message) => Console.WriteLine($"Skipping: {message}");

    public static void Error(string message) => Console.Error.WriteLine(message);
}
