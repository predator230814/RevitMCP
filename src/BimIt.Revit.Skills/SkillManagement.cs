using System.Security.Cryptography;
using System.Text;

namespace BimIt.Revit.Skills;

public sealed record SkillCandidate(string Key, string Name, string? Problem, bool Conflict);
public sealed record SkillPreview(string? Token, bool Import, bool Single, IReadOnlyList<SkillCandidate> Items, string? Problem);

public sealed partial class SkillRegistry
{
    // One pending picker selection per registry. No path or file bytes in the public preview.
    private sealed record CandidateVersion(string Key, string Directory, string? Hash, string Existing);
    private sealed record Pending(string Path, long Started, SkillPreview Preview, List<CandidateVersion> Versions);
    private Pending? _pending;

    private string? LinkProblem(string full, SkillSettings settings)
    {
        if (IsWithin(full, _options.BuiltInRoot) || IsWithin(full, _options.CustomRoot)
            || IsWithin(_options.BuiltInRoot, full) || IsWithin(_options.CustomRoot, full))
        {
            return "That folder overlaps the built-in or custom Skills folder.";
        }

        if (settings.AllExternal.Any(existing => IsWithin(full, existing) || IsWithin(existing, full)))
        {
            return "That folder is already a Skills source or overlaps one.";
        }

        return settings.AllExternal.Count() >= SkillLimits.MaxExternalSources
            ? "At most " + SkillLimits.MaxExternalSources + " external Skills folders can be added."
            : null;
    }

    public SkillPreview Preview(string path, bool import)
    {
        lock (_gate)
        {
            _pending = null;
            var plan = Inspect(path, import);
            if (plan.Preview.Token is not null)
            {
                _pending = plan;
            }

            return plan.Preview;
        }
    }

    private Pending Inspect(string path, bool import)
    {
        Pending Reject(string message) => new("", 0, new(null, import, false, [], message), []);
        var settings = _settings.Load();
        if (_settings.LoadDiagnostic is not null)
        {
            return Reject(_settings.LoadDiagnostic);
        }

        if (!TryNormalizeFolder(path, out var full) || SkillPackageReader.IsLink(new DirectoryInfo(full)))
        {
            return Reject("Choose a readable folder without a symbolic link or junction.");
        }

        if (!import && LinkProblem(full, settings) is { } problem)
        {
            return Reject(problem);
        }

        var single = File.Exists(Path.Combine(full, SkillLimits.SkillFileName));
        var (source, entries) = ScanSource(SkillSourceKind.External, ExternalSourceId(full), "Preview",
            full, [], create: false, single: single, importing: import);
        if (source.Diagnostic is not null || entries.Count == 0)
        {
            return Reject(source.Diagnostic ?? "Choose a Skill containing SKILL.md or a library with Skills directly inside.");
        }

        var current = Scan(settings, null, createCustom: false);
        var custom = current.Sources.Single(s => s.Kind == SkillSourceKind.Custom);
        var candidates = new List<SkillCandidate>();
        var versions = new List<CandidateVersion>();
        foreach (var entry in entries)
        {
            var target = Path.Combine(_options.CustomRoot, entry.Name);
            var issue = entry.Diagnostic;
            if (entry.Files.Any(file => file.EndsWith("/SKILL.md", StringComparison.OrdinalIgnoreCase)))
            {
                issue = "Nested Skills found. Choose a separate Skill folder.";
            }
            else if (import && entries.Count(other => other.Name == entry.Name) > 1)
            {
                issue = "Multiple folders declare this name. Choose the individual folder.";
            }
            else if (import && (IsWithin(entry.Directory, _options.CustomRoot) || IsWithin(entry.Directory, _options.BuiltInRoot)
                || Directory.Exists(target) || File.Exists(target)))
            {
                issue = "Already installed. Local copies cannot be overwritten.";
            }
            else if (import && (custom.SkillCount >= SkillLimits.MaxSkillsPerSource
                || (custom.Status == SkillStatus.Unavailable && Directory.Exists(_options.CustomRoot))))
            {
                issue = "The local folder is unavailable or full.";
            }

            var existing = current.Entries
                .Where(e => e.Name == entry.Name && e.Status is SkillStatus.Ready or SkillStatus.Conflict)
                .ToArray();
            candidates.Add(new(entry.Key, entry.Name, issue, existing.Length != 0));
            versions.Add(new(entry.Key, entry.Directory, entry.Sha256, GroupVersion(existing)));
        }

        var allowed = import ? candidates.Any(c => c.Problem is null) : candidates.All(c => c.Problem is null);
        var preview = new SkillPreview(allowed ? Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant() : null,
            import, single, candidates, allowed ? null : "Resolve the issues below and choose the folder again.");
        return new(full, _clock.GetTimestamp(), preview, versions);
    }

    public SkillCommandResult Confirm(string token, string? importKey)
    {
        lock (_gate)
        {
            var pending = _pending;
            if (pending is null || pending.Preview.Token != token)
            {
                return new(false, "Preview unavailable. Choose the folder again.", Reload());
            }

            _pending = null;
            if (_clock.GetElapsedTime(pending.Started) >= TimeSpan.FromMinutes(5)
                || pending.Preview.Import != (importKey is not null))
            {
                return new(false, "Preview expired or invalid. Choose the folder again.", Reload());
            }

            var fresh = Inspect(pending.Path, pending.Preview.Import);
            if (fresh.Preview.Token is null || pending.Preview.Single != fresh.Preview.Single
                || !pending.Versions.SequenceEqual(fresh.Versions) || !pending.Preview.Items.SequenceEqual(fresh.Preview.Items))
            {
                return new(false, "The selection changed. Preview it again.", Reload());
            }

            if (importKey is null)
            {
                return AddExternalSource(pending.Path, fresh.Preview.Single);
            }

            var chosen = fresh.Preview.Items.SingleOrDefault(c => c.Key == importKey && c.Problem is null);
            if (chosen is null)
            {
                return new(false, "Select one valid Skill to import.", Reload());
            }

            var package = fresh.Versions.Single(v => v.Key == chosen.Key);
            return Import(package.Directory, package.Hash);
        }
    }

    public void CancelPreview(string token)
    {
        lock (_gate)
        {
            if (_pending?.Preview.Token == token)
            {
                _pending = null;
            }
        }
    }

    public static string GroupVersion(IEnumerable<SkillEntry> group)
    {
        var version = string.Join('|', group.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => e.Key + ":" + e.Sha256));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(version))).ToLowerInvariant();
    }

    public SkillCommandResult ResolveConflict(string key, string version)
    {
        lock (_gate)
        {
            var settings = _settings.Load();
            _catalog = Scan(settings, _settings.LoadDiagnostic);
            var winner = _catalog.Entries.SingleOrDefault(e => e.Key == key && e.Status == SkillStatus.Conflict);
            var group = _catalog.Entries.Where(e => e.Status == SkillStatus.Conflict && e.Name == winner?.Name).ToArray();
            if (winner is null || group.Length < 2 || GroupVersion(group) != version
                || _settings.LoadDiagnostic is not null)
            {
                return new(false, "The conflict changed. Review all copies again.", _catalog);
            }

            settings.Disabled.AddRange(group.Where(e => e.Key != key).Select(e => e.Key));
            if (!TrySave(settings, out var failure))
            {
                return new(false, failure, _catalog);
            }

            return new(true, "Kept " + winner.Name + " enabled. Other copies disabled.", Reload());
        }
    }
}
