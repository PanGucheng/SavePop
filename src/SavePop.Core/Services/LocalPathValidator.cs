using System.Runtime.InteropServices;
using System.Text;
using SavePop.Core.Compat;

namespace SavePop.Core.Services;

public enum LocalFileCheckStatus
{
    Readable = 0,
    InvalidPath = 1,
    NotFound = 2,
    Unreadable = 3
}

public sealed record LocalFileCheckResult(
    LocalFileCheckStatus Status,
    string? NormalizedPath = null,
    long FileLength = 0,
    DateTime LastWriteTimeUtc = default,
    string? ErrorMessage = null)
{
    public bool IsReadable => Status == LocalFileCheckStatus.Readable;
}

public static class LocalPathValidator
{
    private static readonly string[] DisallowedUriPrefixes =
    [
        "http://",
        "https://",
        "ftp://",
        "ftps://",
        "dav:",
        "file://",
        "ms-word:",
        "ms-excel:",
        "ms-powerpoint:",
        "onedrive:"
    ];

    public static bool IsValidLocalFilePath(string? fullName, string? directoryPath)
    {
        if (fullName is null || directoryPath is null ||
            string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(directoryPath))
        {
            return false;
        }

        string trimmedFull = fullName.Trim();
        string trimmedDir = directoryPath.Trim();

        foreach (string prefix in DisallowedUriPrefixes)
        {
            if (trimmedFull.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                trimmedDir.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        // Reject URI-like paths containing "://"
        if (RuntimeCompat.ContainsOrdinal(trimmedFull, "://") ||
            RuntimeCompat.ContainsOrdinal(trimmedDir, "://"))
        {
            return false;
        }

        if (!RuntimeCompat.IsPathFullyQualified(trimmedFull))
        {
            return false;
        }

        // Must be either drive-rooted (C:\...) or UNC (\\server\share\...)
        bool isDriveRooted = trimmedFull.Length >= 3 &&
                             char.IsLetter(trimmedFull[0]) &&
                             trimmedFull[1] == ':' &&
                             (trimmedFull[2] == '\\' || trimmedFull[2] == '/');

        bool isUnc = trimmedFull.StartsWith(@"\\", StringComparison.Ordinal) &&
                     trimmedFull.Length > 4;

        if (!isDriveRooted && !isUnc)
        {
            return false;
        }

        try
        {
            _ = Path.GetFullPath(trimmedFull);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static string? TryNormalizePath(string? path)
    {
        if (path is null || string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            string full = Path.GetFullPath(path.Trim());
            // Expand 8.3 short paths (e.g., C:\Users\PANGUC~1\... returned by WPS) when possible
            if (RuntimeCompat.ContainsChar(full, '~'))
            {
                string? expanded = TryGetLongPathName(full);
                if (expanded is not null && !string.IsNullOrWhiteSpace(expanded))
                {
                    full = expanded;
                }
            }

            return full;
        }
        catch
        {
            return null;
        }
    }

    private static string? TryGetLongPathName(string path)
    {
        uint required = GetLongPathNameW(path, null, 0);
        if (required == 0 || required > 32767)
        {
            return null;
        }

        var sb = new StringBuilder((int)required + 1);
        uint len = GetLongPathNameW(path, sb, (uint)sb.Capacity);
        return len > 0 ? sb.ToString(0, (int)len) : null;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetLongPathNameW(string lpszShortPath, StringBuilder? lpszLongPath, uint cchBuffer);

    public static LocalFileCheckResult CheckFileReadable(string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return new LocalFileCheckResult(LocalFileCheckStatus.InvalidPath, ErrorMessage: "文件路径为空");
        }

        string? normalized = TryNormalizePath(filePath);
        if (normalized is null || !IsValidLocalFilePath(normalized, Path.GetDirectoryName(normalized)))
        {
            return new LocalFileCheckResult(LocalFileCheckStatus.InvalidPath, ErrorMessage: "不是有效的本地文件路径");
        }

        if (!File.Exists(normalized))
        {
            return new LocalFileCheckResult(LocalFileCheckStatus.NotFound, normalized, ErrorMessage: "文件不存在");
        }

        try
        {
            using var stream = new FileStream(
                normalized,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);

            var info = new FileInfo(normalized);
            return new LocalFileCheckResult(
                LocalFileCheckStatus.Readable,
                normalized,
                info.Length,
                info.LastWriteTimeUtc);
        }
        catch (FileNotFoundException ex)
        {
            return new LocalFileCheckResult(LocalFileCheckStatus.NotFound, normalized, ErrorMessage: ex.Message);
        }
        catch (DirectoryNotFoundException ex)
        {
            return new LocalFileCheckResult(LocalFileCheckStatus.NotFound, normalized, ErrorMessage: ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new LocalFileCheckResult(LocalFileCheckStatus.Unreadable, normalized, ErrorMessage: ex.Message);
        }
    }

    public static bool PathsEqual(string? pathA, string? pathB)
    {
        if (string.IsNullOrWhiteSpace(pathA) || string.IsNullOrWhiteSpace(pathB))
        {
            return false;
        }

        string? normA = TryNormalizePath(pathA);
        string? normB = TryNormalizePath(pathB);
        if (normA is null || normB is null)
        {
            return false;
        }

        return string.Equals(normA, normB, StringComparison.OrdinalIgnoreCase);
    }
}
