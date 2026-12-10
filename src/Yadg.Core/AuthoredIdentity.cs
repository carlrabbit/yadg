using System.Text.RegularExpressions;

namespace Yadg.Core;

/// <summary>
/// Shared grammar for optional authored object IDs and private generated processing keys.
/// Authored IDs keep the public grammar; generated keys start outside it and are never public references.
/// </summary>
public static class AuthoredIdentity
{
    public const string IdPattern = "[A-Za-z][A-Za-z0-9_-]*";

    /// <summary>Prefix reserved for private generated keys; it cannot start an authored identifier.</summary>
    public const string PrivatePrefix = "_auto-";

    /// <summary>
    /// One attribute block: <c>{#id}</c>, <c>{caption="..."}</c> or <c>{#id caption="..."}</c>.
    /// Named groups <c>id</c> and <c>caption</c> are populated when present.
    /// </summary>
    public const string AttributeBlockPattern =
        "\\{(?:#(?<id>" + IdPattern + ")(?:\\s+caption=\"(?<caption>[^\"]*)\")?|caption=\"(?<caption>[^\"]*)\")\\}";

    /// <summary>Fence or info-string metadata: optional attribute block after a literal label.</summary>
    public static Regex LabelInfo(string label) => new(
        "^" + Regex.Escape(label) + "(?:\\s+" + AttributeBlockPattern + ")?$",
        RegexOptions.CultureInvariant
    );

    /// <summary>Returns an optional named group value, or null when that attribute is absent.</summary>
    public static string? Group(Match match, string name) =>
        match.Groups[name].Success ? match.Groups[name].Value : null;

    /// <summary>True when the text is valid public authored-ID grammar (the whole string).</summary>
    public static bool IsAuthoredIdSyntax(string text) =>
        Regex.IsMatch(text, "^" + IdPattern + "$", RegexOptions.CultureInvariant);

    /// <summary>Returns the authored ID, or a private generated key when none was written.</summary>
    public static string ForObject(string? authoredId) =>
        authoredId ?? PrivatePrefix + Guid.NewGuid().ToString("N");

    /// <summary>True for generated keys, which are processing identities and never public references.</summary>
    public static bool IsPrivate(string id) => id.StartsWith(PrivatePrefix, StringComparison.Ordinal);

    /// <summary>Returns the authored ID for public listings and selectors; null for private processing keys.</summary>
    public static string? PublicId(string id) => IsPrivate(id) ? null : id;

    /// <summary>
    /// Human-facing label: an explicit ID as authored, otherwise a neutral kind-and-location description
    /// (never the generated key).
    /// </summary>
    public static string Describe(
        string id,
        string kind,
        string? sourcePath,
        int? sourceLine = null
    ) =>
        IsPrivate(id) ? SourceDescription(kind, sourcePath, sourceLine) : id;

    /// <summary>Neutral "kind at file:line" description of an object without an authored ID.</summary>
    public static string SourceDescription(
        string kind,
        string? sourcePath,
        int? sourceLine = null
    )
    {
        // Diagnostic locations may already carry ":line"; the line is reported once, from sourceLine.
        var path = string.IsNullOrEmpty(sourcePath)
            ? null
            : Regex.Replace(sourcePath, @":\d+$", string.Empty);

        var file = string.IsNullOrEmpty(path) ? "source" : System.IO.Path.GetFileName(path);

        return sourceLine is int line ? $"{kind} at {file}:{line}" : $"{kind} in {file}";
    }

    /// <summary>User-facing label: <c>kind "id"</c> for an explicit ID, otherwise a neutral source description.</summary>
    public static string Label(
        string id,
        string kind,
        string? sourcePath,
        int? sourceLine = null
    ) =>
        IsPrivate(id)
            ? SourceDescription(kind, sourcePath, sourceLine)
            : $"{kind} \"{id}\"";

    /// <summary>Single-quoted explicit ID (<c>'id'</c>), or a neutral source description for private keys; for diagnostics.</summary>
    public static string Name(
        string id,
        string kind,
        string? sourcePath,
        int? sourceLine = null
    ) =>
        IsPrivate(id) ? SourceDescription(kind, sourcePath, sourceLine) : $"'{id}'";

    /// <summary>Label for a figure in user-facing text.</summary>
    public static string FigureLabel(YadgFigure figure) =>
        Label(figure.Id, "figure", figure.SourcePath, figure.SourceLine);
}
