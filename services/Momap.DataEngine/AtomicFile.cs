using System.Runtime.InteropServices;

namespace Momap.DataEngine;

internal static class AtomicFile
{
    private const int PosixFileExists = 17;

    public static bool TryPublish(string temporary, string destination)
    {
        if (!OperatingSystem.IsWindows())
        {
            // Unix File.Move can check existence before renaming. A hard link claims the
            // destination in one operation and exposes only the complete, closed file.
            if (Link(temporary, destination) == 0)
            {
                return true;
            }

            var error = Marshal.GetLastPInvokeError();
            if (error == PosixFileExists)
            {
                return false;
            }

            throw new IOException($"Could not publish the immutable file (link errno {error}).");
        }

        try
        {
            File.Move(temporary, destination, overwrite: false);
            return true;
        }
        catch (IOException) when (File.Exists(destination))
        {
            return false;
        }
    }

    [DllImport("libc", EntryPoint = "link", SetLastError = true)]
    private static extern int Link(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string source,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string destination);
}
