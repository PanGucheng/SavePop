using System.Text;
using SavePop.Core.Compat;

namespace SavePop.Core.Services;

public static class EdgePdfPathParser
{
    private static readonly string[] BlockedSchemes =
    [
        "http://",
        "https://",
        "edge://",
        "chrome://",
        "about:",
        "view-source:",
        "blob:",
        "data:",
        "javascript:",
        "ftp://",
        "ftps://",
        "mailto:"
    ];

    /// <summary>
    /// Parses an Edge Omnibox value into a normalized local .pdf file path.
    /// Returns null for web URLs, non-PDF files, or invalid paths.
    /// </summary>
    public static string? TryParseLocalPdfPath(string? omniboxValue)
    {
        if (omniboxValue is null || string.IsNullOrWhiteSpace(omniboxValue))
        {
            return null;
        }

        string raw = omniboxValue.Trim();

        foreach (string scheme in BlockedSchemes)
        {
            if (raw.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
        }

        // Strip PDF viewer URL fragments (e.g. #page=3, #view=FitH) and query strings
        int hashIdx = raw.IndexOf('#');
        if (hashIdx >= 0)
        {
            raw = raw.Substring(0, hashIdx);
        }

        int queryIdx = raw.IndexOf('?');
        if (queryIdx >= 0)
        {
            raw = raw.Substring(0, queryIdx);
        }

        string candidate;
        if (raw.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
        {
            if (Uri.TryCreate(raw, UriKind.Absolute, out Uri? fileUri) && fileUri.IsFile)
            {
                candidate = fileUri.LocalPath;
            }
            else
            {
                return null;
            }
        }
        else
        {
            // Reject any other unknown URI scheme like "ms-edge://..."
            if (RuntimeCompat.ContainsOrdinal(raw, "://"))
            {
                return null;
            }

            // Edge's Omnibox strips "file:///" for local files and encodes spaces as "%20"
            string normalizedSlashes = raw.Replace('/', '\\');
            candidate = SafePercentDecode(normalizedSlashes);
        }

        if (!string.Equals(Path.GetExtension(candidate), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string? dir = Path.GetDirectoryName(candidate);
        if (!LocalPathValidator.IsValidLocalFilePath(candidate, dir))
        {
            return null;
        }

        return LocalPathValidator.TryNormalizePath(candidate);
    }

    private static string SafePercentDecode(string input)
    {
        if (!RuntimeCompat.ContainsChar(input, '%'))
        {
            return input;
        }

        // Decode valid UTF-8 percent-encoded sequences while leaving literal '%' characters intact
        // (e.g., "50%报告.pdf" stays valid instead of throwing UriFormatException).
        var result = new StringBuilder(input.Length);
        var byteBuffer = new List<byte>();

        void FlushBytes()
        {
            if (byteBuffer.Count > 0)
            {
                result.Append(Encoding.UTF8.GetString(byteBuffer.ToArray()));
                byteBuffer.Clear();
            }
        }

        for (int i = 0; i < input.Length; i++)
        {
            if (input[i] == '%' && i + 2 < input.Length &&
                TryParseHexByte(input[i + 1], input[i + 2], out byte decoded))
            {
                byteBuffer.Add(decoded);
                i += 2;
            }
            else
            {
                FlushBytes();
                result.Append(input[i]);
            }
        }

        FlushBytes();
        return result.ToString();
    }

    private static bool TryParseHexByte(char hi, char lo, out byte value)
    {
        int h = HexVal(hi);
        int l = HexVal(lo);
        if (h < 0 || l < 0)
        {
            value = 0;
            return false;
        }

        value = (byte)((h << 4) | l);
        return true;
    }

    private static int HexVal(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        >= 'a' and <= 'f' => c - 'a' + 10,
        >= 'A' and <= 'F' => c - 'A' + 10,
        _ => -1
    };
}
