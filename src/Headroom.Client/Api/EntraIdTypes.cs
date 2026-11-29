namespace Headroom.Client.Api;

// API types of the Entra ID group and the import (ADR 0022). Field names are a contract.

public record EntraGroupResponse(string Type, string Id, string Name);

/// <summary>Chosen is null until a Planner chooses a group. Found holds the last group search of this Planner.</summary>
public record EntraGroupSettingsResponse(string Type, EntraGroupResponse? Chosen, IReadOnlyList<EntraGroupResponse> Found);

/// <summary>Id is one of the groups that the last search found.</summary>
public record ChooseEntraGroupRequest(string Id);

public record ImportPersonResponse(string Type, Guid Id, string Name);

/// <summary>A group member who is not a linked Person yet. LinksTo is the Person with the same email: the import links them.</summary>
public record ImportMemberResponse(string Type, string Id, string Name, string? Email, ImportPersonResponse? LinksTo);

/// <summary>
/// What the import will do. LinkedMembers are already People: the import updates their name, email and photo.
/// LeftGroup are linked People who are no longer in the group. The import does not change them.
/// </summary>
public record ImportPreviewResponse(
    string Type, string GroupName, IReadOnlyList<ImportMemberResponse> NewMembers, int LinkedMembers,
    IReadOnlyList<ImportPersonResponse> UnlinkedPeople, IReadOnlyList<ImportPersonResponse> LeftGroup);

/// <summary>Links maps a member id to the Unlinked Person that the member is. Every other new member becomes a new Person.</summary>
public record ImportRequest(IReadOnlyDictionary<string, Guid> Links);

public record ImportResultResponse(string Type, int Added, int Linked, int Updated, IReadOnlyList<ImportPersonResponse> LeftGroup);
