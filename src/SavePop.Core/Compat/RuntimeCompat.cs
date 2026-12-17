#if NETFRAMEWORK
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace System.Runtime.CompilerServices
{
    [EditorBrowsable(EditorBrowsableState.Never)]
    internal static class IsExternalInit { }
}
#endif

namespace SavePop.Core.Compat
{
    internal static class RuntimeCompat
    {
        public static int Clamp(int value, int min, int max)
        {
#if NETFRAMEWORK
            if (value < min) return min;
            if (value > max) return max;
            return value;
#else
            return Math.Clamp(value, min, max);
#endif
        }

        public static bool ContainsIgnoreCase(string source, string value)
        {
            return source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool ContainsOrdinal(string source, string value)
        {
            return source.IndexOf(value, StringComparison.Ordinal) >= 0;
        }

        public static bool ContainsChar(string source, char value)
        {
            return source.IndexOf(value) >= 0;
        }

        public static bool IsPathFullyQualified(string path)
        {
#if NETFRAMEWORK
            if (string.IsNullOrEmpty(path) || path.Length < 2)
            {
                return false;
            }

            if ((path[0] == '\\' || path[0] == '/') && (path[1] == '\\' || path[1] == '/'))
            {
                return true;
            }

            return path.Length >= 3 &&
                   char.IsLetter(path[0]) &&
                   path[1] == ':' &&
                   (path[2] == '\\' || path[2] == '/');
#else
            return Path.IsPathFullyQualified(path);
#endif
        }

        public static string? GetCurrentProcessPath()
        {
#if NETFRAMEWORK
            try
            {
                return Process.GetCurrentProcess().MainModule?.FileName;
            }
            catch
            {
                return System.Reflection.Assembly.GetEntryAssembly()?.Location;
            }
#else
            return Environment.ProcessPath;
#endif
        }

        public static void MoveFileOverwrite(string sourcePath, string destPath)
        {
#if NETFRAMEWORK
            if (!MoveFileExW(sourcePath, destPath, MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH))
            {
                if (File.Exists(destPath))
                {
                    File.Delete(destPath);
                }

                File.Move(sourcePath, destPath);
            }
#else
            File.Move(sourcePath, destPath, overwrite: true);
#endif
        }

#if NETFRAMEWORK
        private const uint MOVEFILE_REPLACE_EXISTING = 0x00000001;
        private const uint MOVEFILE_WRITE_THROUGH = 0x00000008;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool MoveFileExW(string lpExistingFileName, string lpNewFileName, uint dwFlags);
#endif
    }
}
