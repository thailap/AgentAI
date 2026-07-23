using System.Text.RegularExpressions;

namespace Brain.Application.Policies;

public static class PermissionManifest
{
    public const string PermissionUnsandboxed = "unsandboxed";
    public const string PermissionNetwork = "network";
    public const string PermissionFileSystem = "file_system";
    public const string PermissionCommandExecution = "command_execution";
    public const string PermissionDatabase = "database";
    public const string PermissionBrowserControl = "browser_control";
    public const string PermissionWorkspaceWrite = "workspace_write";
    public const string PermissionAll = "all";

    private static readonly HashSet<string> KnownPermissions = new(StringComparer.OrdinalIgnoreCase)
    {
        PermissionUnsandboxed,
        PermissionNetwork,
        PermissionFileSystem,
        PermissionCommandExecution,
        PermissionDatabase,
        PermissionBrowserControl,
        PermissionWorkspaceWrite,
        PermissionAll
    };

    public static bool IsValidPermission(string? permission)
    {
        if (string.IsNullOrWhiteSpace(permission)) return false;
        var trimmed = permission.Trim();
        return KnownPermissions.Contains(trimmed) || Regex.IsMatch(trimmed, @"^[a-z0-9_-]{2,64}$", RegexOptions.IgnoreCase);
    }

    public static bool IsApproved(string? payload, string requiredPermission = PermissionUnsandboxed)
    {
        if (string.IsNullOrWhiteSpace(payload)) return false;
        var req = requiredPermission.Trim();

        if (payload.Contains("permission-approved:all", StringComparison.OrdinalIgnoreCase) ||
            payload.Contains("permission-approved:unsandboxed", StringComparison.OrdinalIgnoreCase) ||
            payload.Contains($"permission-approved:{req}", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    public static string ExtractRequiredPermission(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return PermissionUnsandboxed;

        var match = Regex.Match(text, @"permission[-_]required:([a-z0-9_-]+)", RegexOptions.IgnoreCase);
        if (match.Success) return match.Groups[1].Value.ToLowerInvariant();

        match = Regex.Match(text, @"(?:requires|denied|elevated)\s+permission[s]?\s*(?::\s*|\s+for\s+)?([a-z0-9_-]+)", RegexOptions.IgnoreCase);
        if (match.Success) return match.Groups[1].Value.ToLowerInvariant();

        return PermissionUnsandboxed;
    }

    public static IReadOnlyCollection<string> ExtractApprovedPermissions(string? payload)
    {
        if (string.IsNullOrWhiteSpace(payload)) return Array.Empty<string>();

        var matches = Regex.Matches(payload, @"permission-approved:([a-z0-9_-]+)", RegexOptions.IgnoreCase);
        if (matches.Count == 0) return Array.Empty<string>();

        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in matches)
        {
            if (m.Success && m.Groups.Count > 1)
            {
                set.Add(m.Groups[1].Value.ToLowerInvariant());
            }
        }
        return set.ToList();
    }
}
