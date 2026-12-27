namespace Diyarak.Market.Company;

/// <summary>What makes a project or a contractor's profile another one than moderators agreed to (ADR-0208).</summary>
[Flags]
public enum ProfileChange
{
    None = 0,
    Name = 1,
    Description = 2,
    Place = 4,
    Specialty = 8,
    Photos = 16,
}

/// <summary>What an owner changed after publication, until a moderator has looked at it (ADR-0208).</summary>
/// <param name="What">Everything that changed since a moderator looked.</param>
/// <param name="PreviousName">The name before the first of these changes, if the name changed.</param>
/// <param name="FirstAt">When the first change was made: how long it waits.</param>
/// <param name="LastAt">When the latest change was made.</param>
public sealed record ProfileChanges(ProfileChange What, string? PreviousName, DateTimeOffset FirstAt, DateTimeOffset LastAt)
{
    /// <summary>Adds to what is noted already, and keeps its first time and first name.</summary>
    internal static ProfileChanges? Add(ProfileChanges? noted, ProfileChange what, string nameBefore, DateTimeOffset at)
    {
        if (what == ProfileChange.None)
            return noted;

        string? previousName = noted?.PreviousName ?? (what.HasFlag(ProfileChange.Name) ? nameBefore : null);
        return new ProfileChanges((noted?.What ?? ProfileChange.None) | what, previousName, noted?.FirstAt ?? at, at);
    }
}
