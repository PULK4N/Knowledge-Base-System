namespace SharedModule.Constants;

public static class StateDataAggregateIds
{
    public static Guid Schedules =>
        Guid.Parse("00000000-0000-0000-0000-000000000007");

    public static Guid AgentCoordination =>
        Guid.Parse("00000000-0000-0000-0000-000000000006");

    public static Guid Settings =>
        Guid.Parse("00000000-0000-0000-0000-000000000004");

    public static Guid UserActionMemory =>
        Guid.Parse("10000000-0000-0000-0000-000000000000");
    public static Guid SessionAggregateMap =>
        Guid.Parse("00000000-0000-0000-0000-000000000001");
    public static Guid GeneralPolicies =>
        Guid.Parse("00000000-0000-0000-0000-000000000002");
    public static Guid RepositoryToProjectMap =>
        Guid.Parse("00000000-0000-0000-0000-000000000003");
    public static Guid AdministratorAccount =>
        Guid.Parse("00000000-0000-0000-0000-000000000005");
}
