using System.IO;

namespace PortHawk.Services;

/// <summary>
/// Filesystem path completion: given a partial path, suggests matching files and folders.
/// Pure and side-effect-free (bar reading the filesystem) so it can be unit-tested.
/// </summary>
public static class PathAutocomplete
{
    /// <summary>
    /// Suggestions for <paramref name="input"/>, folders first, each an absolute path (folders keep
    /// a trailing separator so they chain). Returns empty for blank input or unreadable locations.
    /// </summary>
    public static IReadOnlyList<string> GetSuggestions(string? input, int max = 12)
    {
        if (string.IsNullOrWhiteSpace(input)) return Array.Empty<string>();

        try
        {
            // Split the input into the directory to list and the partial leaf to match.
            string dir, partial;
            if (EndsWithSeparator(input))
            {
                dir = input;
                partial = "";
            }
            else
            {
                dir = Path.GetDirectoryName(input) ?? "";
                partial = Path.GetFileName(input);
            }

            // "C", "C:" etc. — no directory yet, so suggest matching drive roots.
            if (string.IsNullOrEmpty(dir))
                return DriveSuggestions(input, max);

            if (!Directory.Exists(dir)) return Array.Empty<string>();

            var results = new List<string>(max);

            foreach (var d in Directory.EnumerateDirectories(dir))
            {
                if (Matches(d, partial)) results.Add(EnsureTrailingSeparator(d));
                if (results.Count >= max) return results;
            }
            foreach (var f in Directory.EnumerateFiles(dir))
            {
                if (Matches(f, partial)) results.Add(f);
                if (results.Count >= max) return results;
            }
            return results;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return Array.Empty<string>();
        }
    }

    static IReadOnlyList<string> DriveSuggestions(string input, int max)
    {
        var results = new List<string>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            if (drive.Name.StartsWith(input, StringComparison.OrdinalIgnoreCase))
            {
                results.Add(drive.Name);
                if (results.Count >= max) break;
            }
        }
        return results;
    }

    static bool Matches(string fullPath, string partial)
        => partial.Length == 0
        || Path.GetFileName(fullPath).StartsWith(partial, StringComparison.OrdinalIgnoreCase);

    static bool EndsWithSeparator(string s)
        => s.EndsWith(Path.DirectorySeparatorChar) || s.EndsWith(Path.AltDirectorySeparatorChar);

    static string EnsureTrailingSeparator(string s)
        => EndsWithSeparator(s) ? s : s + Path.DirectorySeparatorChar;
}
