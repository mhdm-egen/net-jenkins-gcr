using System.Text.RegularExpressions;

namespace CodeMigration.Infrastructure.Recipes;

/// <summary>
/// Pure, testable helpers for the NuGet-modernization recipe: find package references in project
/// files, pick a newer stable version, and rewrite a version attribute in place (format-preserving).
/// Handles the single-line attribute forms of <c>&lt;PackageReference&gt;</c> and
/// <c>&lt;PackageVersion&gt;</c> (central package management); the child-element
/// <c>&lt;Version&gt;…&lt;/Version&gt;</c> form and multi-line tags are out of scope for v0.
/// </summary>
internal static class NuGetProjectScanner
{
    internal sealed record PackageRef(string File, string PackageId, string CurrentVersion);

    private static readonly RegexOptions Opts = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    // Include-then-Version and Version-then-Include on a single <PackageReference|PackageVersion> tag.
    private static readonly Regex IncludeThenVersion = new(
        "<Package(?:Reference|Version)\\b[^>]*?\\bInclude\\s*=\\s*\"([^\"]+)\"[^>]*?\\bVersion\\s*=\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex VersionThenInclude = new(
        "<Package(?:Reference|Version)\\b[^>]*?\\bVersion\\s*=\\s*\"([^\"]+)\"[^>]*?\\bInclude\\s*=\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Scan every *.csproj + Directory.Packages.props under <paramref name="rootDir"/>.</summary>
    public static IReadOnlyList<PackageRef> ScanPackageRefs(string rootDir)
    {
        var files = Directory.EnumerateFiles(rootDir, "*.csproj", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(rootDir, "Directory.Packages.props", SearchOption.AllDirectories))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        var seen = new HashSet<(string, string)>();
        var result = new List<PackageRef>();
        foreach (var file in files)
        {
            string text;
            try { text = File.ReadAllText(file); }
            catch { continue; }

            foreach (Match m in IncludeThenVersion.Matches(text))
                Add(file, m.Groups[1].Value, m.Groups[2].Value);
            foreach (Match m in VersionThenInclude.Matches(text))
                Add(file, m.Groups[2].Value, m.Groups[1].Value);
        }
        return result;

        void Add(string file, string id, string version)
        {
            id = id.Trim(); version = version.Trim();
            if (id.Length == 0 || version.Length == 0) return;
            if (seen.Add((file.ToLowerInvariant(), id.ToLowerInvariant())))
                result.Add(new PackageRef(file, id, version));
        }
    }

    /// <summary>Pick the highest stable version strictly newer than <paramref name="current"/>.
    /// Returns false when current is a range/floating/non-numeric version or nothing newer is stable.</summary>
    public static bool TryPickUpgrade(string current, IReadOnlyList<string> available, out string? target)
    {
        target = null;
        var cur = Parse(current);
        if (cur is null) return false; // skip ranges (e.g. [1.0,2.0)), floating (1.0.*), non-numeric

        int[]? best = null;
        foreach (var v in available)
        {
            if (!IsStable(v)) continue;
            var pv = Parse(v);
            if (pv is null) continue;
            if (Compare(pv, cur) <= 0) continue;           // must be strictly newer
            if (best is null || Compare(pv, best) > 0) { best = pv; target = v; }
        }
        return target is not null;
    }

    /// <summary>Replace a single package's version attribute in the file text (both attribute orders).
    /// Only swaps occurrences whose version equals <paramref name="oldVersion"/>. Returns whether it changed.</summary>
    public static (string Text, bool Changed) ApplyUpgrade(string fileText, string packageId, string oldVersion, string newVersion)
    {
        var id = Regex.Escape(packageId);
        var old = Regex.Escape(oldVersion);
        var changed = false;

        var p1 = new Regex($"(<Package(?:Reference|Version)\\b[^>]*?\\bInclude\\s*=\\s*\"{id}\"[^>]*?\\bVersion\\s*=\\s*\")({old})(\")", Opts);
        fileText = p1.Replace(fileText, m => { changed = true; return m.Groups[1].Value + newVersion + m.Groups[3].Value; });

        var p2 = new Regex($"(<Package(?:Reference|Version)\\b[^>]*?\\bVersion\\s*=\\s*\")({old})(\"[^>]*?\\bInclude\\s*=\\s*\"{id}\")", Opts);
        fileText = p2.Replace(fileText, m => { changed = true; return m.Groups[1].Value + newVersion + m.Groups[3].Value; });

        return (fileText, changed);
    }

    /// <summary>The major component (or -1 if unparseable) — used to flag risky major bumps.</summary>
    public static int Major(string version) => Parse(version) is { Length: > 0 } p ? p[0] : -1;

    private static bool IsStable(string v) => !v.Contains('-');

    private static int[]? Parse(string v)
    {
        if (string.IsNullOrWhiteSpace(v)) return null;
        v = v.Trim();
        if (v.IndexOfAny(new[] { '[', ']', '(', ')', '*', ',', ' ' }) >= 0) return null; // range/floating
        var core = v.Split('-')[0].Split('+')[0];
        var parts = core.Split('.');
        var nums = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
            if (!int.TryParse(parts[i], out nums[i])) return null;
        return nums;
    }

    private static int Compare(int[] a, int[] b)
    {
        var n = Math.Max(a.Length, b.Length);
        for (var i = 0; i < n; i++)
        {
            var ai = i < a.Length ? a[i] : 0;
            var bi = i < b.Length ? b[i] : 0;
            if (ai != bi) return ai.CompareTo(bi);
        }
        return 0;
    }
}
