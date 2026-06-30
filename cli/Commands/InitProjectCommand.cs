using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace McpDemo.Cli.Commands;

/// <summary>
/// Renames the Curiosity Workspace template to a new project name: replaces the
/// name inside text files, then renames the matching <c>.sln</c>/<c>.csproj</c>
/// files. Run once after cloning. Port of <c>scripts/init-project.sh</c>.
/// </summary>
internal static class InitProjectCommand
{
    // File contents that may reference the project name. (.yml/.yaml are included
    // so docker-compose's `dotnet run --project` paths stay in sync after a rename.)
    private static readonly string[] ContentExtensions =
        [".sln", ".csproj", ".cs", ".md", ".json", ".yml", ".yaml"];

    public static void Run(string? name)
    {
        var root = Repo.RootDir;
        var currentName = Repo.DetectProjectName();

        Out.Info("");
        Out.Info("Curiosity Workspace - Project Initializer");
        Out.Info("=========================================");
        Out.Info($"Current project name : {currentName}");
        Out.Info("");

        var newName = (string.IsNullOrWhiteSpace(name)
                ? Prompt("Enter new project name (PascalCase, e.g. AcmeMedDB): ")
                : name)
            .Replace(" ", string.Empty);

        if (string.IsNullOrEmpty(newName))
            throw new CliException("Name cannot be empty.");

        if (newName == currentName)
        {
            Out.Info("New name matches the current name - nothing to do.");
            return;
        }

        if (!Regex.IsMatch(newName, @"^[A-Za-z][A-Za-z0-9.]*$"))
            throw new CliException("Name must start with a letter and contain only letters, digits, and dots.");

        Out.Info("");
        Out.Info($"Renaming '{currentName}' -> '{newName}' ...");

        // 1. Replace content in all text files.
        foreach (var file in EnumerateFiles(root, ContentExtensions, skipBinObj: true))
        {
            var content = File.ReadAllText(file);
            if (!content.Contains(currentName))
                continue;
            File.WriteAllText(file, content.Replace(currentName, newName));
            Out.Info($"  updated  {Relative(root, file)}");
        }

        // 2. Rename .sln / .csproj files whose names contain the old project name.
        foreach (var file in EnumerateFiles(root, [".sln", ".csproj"], skipBinObj: false))
        {
            var fileName = Path.GetFileName(file);
            var renamed = fileName.Replace(currentName, newName);
            if (renamed == fileName)
                continue;
            var target = Path.Combine(Path.GetDirectoryName(file)!, renamed);
            File.Move(file, target);
            Out.Info($"  renamed  {fileName} -> {renamed}");
        }

        Out.Info("");
        Out.Info($"Done. Project is now '{newName}'.");
    }

    private static IEnumerable<string> EnumerateFiles(string root, string[] extensions, bool skipBinObj)
    {
        var exts = new HashSet<string>(extensions, StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            if (!exts.Contains(Path.GetExtension(file)))
                continue;
            if (IsExcluded(root, file, skipBinObj))
                continue;
            yield return file;
        }
    }

    private static bool IsExcluded(string root, string file, bool skipBinObj)
    {
        var rel = Relative(root, file);
        var segments = rel.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        foreach (var seg in segments)
        {
            if (seg == ".git")
                return true;
            if (skipBinObj && (seg == "bin" || seg == "obj"))
                return true;
        }
        return false;
    }

    private static string Relative(string root, string file)
        => Path.GetRelativePath(root, file);

    private static string Prompt(string message)
    {
        Console.Write(message);
        return Console.ReadLine()?.Trim() ?? string.Empty;
    }
}
