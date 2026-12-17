using System;
using System.Runtime.InteropServices;

namespace PixelPeek;

/// <summary>
/// Detects whether the app was started from a terminal or from the desktop (file manager, launcher, shortcut, etc.)
/// </summary>
internal static class TerminalDetection
{
    private const int AttachParentProcess = -1;

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachConsole(int dwProcessId);

    /// <summary>
    /// Returns true if the app has a terminal it can write to.
    /// </summary>
    /// <remarks>
    /// On Windows the app is built as a WinExe, so it never gets a console of its own. Attaching to the parent
    /// process' console succeeds when started from cmd/PowerShell/Windows Terminal, and fails when started from
    /// Explorer or a shortcut. This must be called before anything touches <see cref="Console"/>.
    ///
    /// On Linux/macOS, a terminal gives the process a TTY on its standard streams. When started from a desktop
    /// launcher they are typically /dev/null, a pipe or the journal instead. Any one of them being a TTY counts,
    /// so piping the output (e.g. <c>pixelpeek --help | less</c>) still counts as a terminal.
    /// </remarks>
    public static bool IsStartedFromTerminal()
    {
        if (OperatingSystem.IsWindows())
        {
            return AttachConsole(AttachParentProcess);
        }

        return !Console.IsInputRedirected ||
               !Console.IsOutputRedirected ||
               !Console.IsErrorRedirected;
    }
}
