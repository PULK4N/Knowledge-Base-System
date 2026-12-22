namespace IdentityModule.API.Requests;

public sealed record SetAgentDelegationsRequest(List<Guid> Children, uint ExpectedRevision);
