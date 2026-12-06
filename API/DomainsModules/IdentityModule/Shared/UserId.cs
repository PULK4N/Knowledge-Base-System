namespace IdentityModule.Shared;

/// <summary>Identifies an account (administrator or agent) when another aggregate refers to it.</summary>
public readonly record struct UserId(Guid Value)
{
    public static UserId FromDatabaseGuid(Guid value) =>
        new(value);
}
