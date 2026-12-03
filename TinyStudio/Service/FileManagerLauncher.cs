using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace TinyStudio.Service;

public static class FileManagerLauncher
{
    private const int FileManager1TimeoutMilliseconds = 3000;
    
    public static async Task<bool> RevealAsync(string path)
    {
        var folder = Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(folder))
        {
            folder = path;
        }

        try
        {
            if (OperatingSystem.IsWindows())
            {
                if (ExplorerOpensFolders())
                {
                    return SelectInExplorer(path);
                }

                return OpenFolder(folder);
            }

            if (OperatingSystem.IsMacOS())
            {
                return Run("open", "-R", path);
            }

            // The desktop's FileManager1 interface is the standard way to ask the user's file manager to show — and
            // select — an item. Not every manager implements it, so the folder is opened when the call is refused.
            if (await ShowItemsAsync(path).ConfigureAwait(false))
            {
                return true;
            }

            return OpenFolder(folder);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            LogService.Warning($"Could not open a file manager for '{path}': {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Hands the folder to the shell, which is what a double-click would do, instead of naming a program.
    /// </summary>
    private static bool OpenFolder(string folder)
    {
        Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();
        return true;
    }

    /// <summary>
    /// Explorer's way of highlighting one item. The switch and its argument are written as one command-line token
    /// because that is the syntax Explorer parses.
    /// </summary>
    private static bool SelectInExplorer(string path)
    {
        Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true })?.Dispose();
        return true;
    }

    private static bool Run(string fileName, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(fileName) { UseShellExecute = false };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        Process.Start(startInfo)?.Dispose();
        return true;
    }

    /// <summary>
    /// Calls <c>org.freedesktop.FileManager1.ShowItems</c> with a single item, the session's <c>startup_id</c> left empty
    /// because this is not launched from a shell.
    /// </summary>
    /// <remarks>
    /// Tried through <c>dbus-send</c> first and <c>gdbus</c> second: they are shipped by different packages, and a desktop
    /// that has one usually lacks the other. Both hand the item over as D-Bus data rather than as a shell string, and the
    /// URI is percent-escaped, so a name containing a comma or a quote cannot be read as part of the call's syntax.
    /// </remarks>
    private static async Task<bool> ShowItemsAsync(string path)
    {
        var uri = ToFileUri(Path.GetFullPath(path));

        var sentByDbusSend = await RunAndWaitAsync(
            "dbus-send",
            "--session",
            "--print-reply",
            $"--reply-timeout={FileManager1TimeoutMilliseconds}",
            "--dest=org.freedesktop.FileManager1",
            "--type=method_call",
            "/org/freedesktop/FileManager1",
            "org.freedesktop.FileManager1.ShowItems",
            "array:string:" + uri,
            "string:").ConfigureAwait(false);

        if (sentByDbusSend)
        {
            return true;
        }

        // gdbus takes the arguments as GVariant text, so the array and the empty startup id are spelled the way GVariant
        // writes them.
        return await RunAndWaitAsync(
            "gdbus",
            "call",
            "--session",
            "--dest=org.freedesktop.FileManager1",
            "--object-path=/org/freedesktop/FileManager1",
            "--method=org.freedesktop.FileManager1.ShowItems",
            $"['{uri}']",
            "''").ConfigureAwait(false);
    }

    /// <summary>
    /// A <c>file://</c> URI for an absolute path, escaped one segment at a time.
    /// </summary>
    /// <remarks>
    /// Built by hand rather than with <see cref="Uri"/>: <c>new Uri(path).AbsoluteUri</c> applies the rules of the
    /// machine it runs on — on Windows a rooted path gains the current drive — and the string has to name the file the
    /// way the file manager will read it. Characters a URI cannot carry raw (spaces, <c>#</c>, non-ASCII) are escaped,
    /// which is what a file manager expects of a path it is handed over D-Bus.
    /// </remarks>
    public static string ToFileUri(string absolutePath)
    {
        var normalized = absolutePath.Replace('\\', '/');
        if (!normalized.StartsWith('/'))
        {
            normalized = "/" + normalized;
        }

        return "file://" + string.Join('/', normalized.Split('/').Select(Uri.EscapeDataString));
    }

    /// <summary>
    /// Runs a tool and reports whether it succeeded. The wait is bounded: a manager that does not answer the call would
    /// otherwise hold the UI for the D-Bus default timeout.
    /// </summary>
    private static async Task<bool> RunAndWaitAsync(string fileName, params string[] arguments)
    {
        try
        {
            var startInfo = new ProcessStartInfo(fileName)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return false;
            }

            // Drained while waiting, so a chatty child cannot fill a pipe and stall the exit it is waiting for.
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();

            using var timeout = new CancellationTokenSource(FileManager1TimeoutMilliseconds);
            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                TryKill(process);
                return false;
            }

            await Task.WhenAll(output, error).ConfigureAwait(false);
            return process.ExitCode == 0;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // dbus-send missing, or no session bus: opening the folder still works without it.
            return false;
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception)
        {
            // It exited between the timeout and the kill.
        }
    }

    [SupportedOSPlatform("windows")]
    private static bool ExplorerOpensFolders()
    {
        try
        {
            using var shell = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Directory\shell")
                              ?? Registry.ClassesRoot.OpenSubKey(@"Directory\shell");

            using var openCommand = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Directory\shell\open\command")
                                    ?? Registry.ClassesRoot.OpenSubKey(@"Directory\shell\open\command")
                                    ?? Registry.ClassesRoot.OpenSubKey(@"Folder\shell\open\command");

            return ExplorerOpensFolders(shell?.GetValue(null) as string, openCommand?.GetValue(null) as string);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// The decision itself, from what the shell has registered: the default verb for a folder, and the command behind
    /// the <c>open</c> verb.
    /// </summary>
    /// <remarks>
    /// A manager that replaced Explorer registers either a different default verb or its own <c>open</c> command. The
    /// stock value of <c>Directory\shell</c> is <c>none</c>, which means "no verb of my own" — folder opening is
    /// inherited — and must not be read as a verb called "none".
    /// </remarks>
    public static bool ExplorerOpensFolders(string? defaultFolderVerb, string? openFolderCommand)
    {
        var overridesDefaultVerb = !string.IsNullOrEmpty(defaultFolderVerb)
                                   && !string.Equals(defaultFolderVerb, "none", StringComparison.OrdinalIgnoreCase)
                                   && !string.Equals(defaultFolderVerb, "open", StringComparison.OrdinalIgnoreCase);

        if (overridesDefaultVerb)
        {
            return false;
        }

        return string.IsNullOrEmpty(openFolderCommand) ||
               openFolderCommand.Contains("explorer", StringComparison.OrdinalIgnoreCase);
    }
}
