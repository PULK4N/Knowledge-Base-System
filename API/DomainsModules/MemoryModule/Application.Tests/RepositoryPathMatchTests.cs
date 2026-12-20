using EventSourcing.Shared.Models;
using MemoryModule.Application.Commands;

namespace MemoryModule.Application.Tests;

public sealed class RepositoryPathMatchTests
{
    private static readonly AggregateId Outer = AggregateId.FromDatabaseGuid(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    private static readonly AggregateId Inner = AggregateId.FromDatabaseGuid(Guid.Parse("22222222-2222-2222-2222-222222222222"));
    private static readonly AggregateId Windows = AggregateId.FromDatabaseGuid(Guid.Parse("33333333-3333-3333-3333-333333333333"));

    private static readonly Dictionary<string, AggregateId> Map = new()
    {
        ["/work/platform"] = Outer,
        ["/work/platform/tools/kb"] = Inner,
        ["C:/bitbucket/code"] = Windows,
    };

    [Theory]
    [InlineData("/work/platform", "outer")]
    [InlineData("/work/platform/", "outer")]
    [InlineData("/work/platform/src/api", "outer")]
    [InlineData("/work/platform/tools/kb", "inner")]
    [InlineData("/work/platform/tools/kb/src", "inner")]
    [InlineData("/work/platform2", null)]
    [InlineData("/Work/platform", null)]
    [InlineData("/workspace", null)]
    [InlineData("", null)]
    [InlineData(@"C:\bitbucket\code\SPA", "windows")]
    [InlineData("c:/BitBucket/Code", "windows")]
    public void The_longest_mapped_repository_containing_the_folder_wins(string folder, string? expected)
    {
        var project = RepositoryPathMatch.Longest(Map, folder);

        Assert.Equal(expected switch
        {
            "outer" => Outer,
            "inner" => Inner,
            "windows" => Windows,
            _ => (AggregateId?)null
        }, project);
    }
}
