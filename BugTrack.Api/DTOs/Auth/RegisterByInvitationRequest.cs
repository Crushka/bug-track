namespace BugTrack.Api.DTOs.Auth;

public sealed record RegisterByInvitationRequest(
    string? Token,
    string? Name,
    string? Login,
    string? Password);