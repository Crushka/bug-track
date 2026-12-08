namespace BugTrack.Api.DTOs.Admin;

public sealed record CreateRegistrationInvitationRequest(string? Role);

public sealed record CreateRegistrationInvitationResponse(string Url);