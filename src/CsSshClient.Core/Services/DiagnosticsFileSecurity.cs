namespace CsSshClient.Core.Services;

internal static class DiagnosticsFileSecurity
{
    public static void TryRestrictToOwner(string path, bool isDirectory)
    {
        if (OperatingSystem.IsWindows()) return;
        try
        {
            if (isDirectory)
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            else
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        catch
        {
            // Best effort: unsupported FS/platform must not break diagnostics.
        }
    }
}
