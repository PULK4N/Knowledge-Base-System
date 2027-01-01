using System.ComponentModel;
using Microsoft.Extensions.AI;
using SkillsModule.Application.Commands;
using SkillsModule.Application.DTOs;
using SkillsModule.Application.Models;
using SkillsModule.Application.Queries;
using SkillsModule.Domain.Models;

namespace SkillsModule.MCP;

public static class SkillMcpFunctions
{
    public static List<AIFunction> Create() =>
    [
        CreateFunction(
            (Func<IServiceProvider, Task<List<SkillSummaryDto>>>)List,
            "skill_list",
            "Lists active skills by name and ID so a skill can be selected before calling other skill tools."
        ),
        CreateFunction(
            (Func<IServiceProvider, string, Task<string?>>)GetByName,
            "skill_get_by_name",
            "Gets an active skill by its exact case-insensitive name as joined Markdown text."
        ),
        CreateFunction(
            (Func<IServiceProvider, string, List<string>, int, Task<SkillSearchResultsDto>>)Search,
            "skill_search",
            "Searches active skill content and references. Two separate inputs: query is a meaningful sentence and drives semantic vector matching, while keywords are the words a chunk must all contain for full-text matching. Returns topMatches with the highest-ranked chunk per skill source, which may repeat one skill, and distinctSources with the best chunk of each different skill; use skill_get or skill_reference_get to load the selected source."
        ),
        CreateFunction(
            (Func<IServiceProvider, Guid, uint, Task<string?>>)Get,
            "skill_get",
            "Gets a skill by ID as joined Markdown text. References marked for automatic loading include their content; other references are listed by path. Set orderNumber to zero for the latest state or to an event order number for historical state."
        ),
        CreateFunction(
            (Func<IServiceProvider, string, string, string, List<string>?, Dictionary<string, SkillReference2>?, Guid?, Guid?, Task<SkillCreatedCommandResult>>)Add,
            "skill_add",
            "Creates a skill. References map relative file paths to content and whether they should load automatically."
        ),
        CreateFunction(
            (Func<IServiceProvider, Guid, string, string, string, List<string>, Guid?, Guid?, Task<SkillCommandResult>>)Update,
            "skill_update",
            "Replaces an existing skill's name, description, content, and tags."
        ),
        CreateFunction(
            (Func<IServiceProvider, Guid, List<string>, Guid?, Guid?, Task<SkillCommandResult>>)SetUseScenarios,
            "skill_use_scenarios_set",
            "Replaces a skill's use scenarios: the ordered list of short lines naming the kinds of work the skill applies to. Pass an empty list to clear them."
        ),
        CreateFunction(
            (Func<IServiceProvider, Guid, Guid?, Guid?, Task<SkillCommandResult>>)Delete,
            "skill_delete",
            "Deletes an existing skill."
        ),
        CreateFunction(
            (Func<IServiceProvider, Guid, string, uint, Task<string?>>)GetReference,
            "skill_reference_get",
            "Gets one skill reference as Markdown text by skill ID and exact relative path. Set orderNumber to zero for the latest state or to an event order number for historical state."
        ),
        CreateFunction(
            (Func<IServiceProvider, Guid, string, string, bool, Guid?, Guid?, Task<SkillCommandResult>>)AddReference,
            "skill_reference_add",
            "Adds a text reference at a relative path. loadAutomatically defaults to false."
        ),
        CreateFunction(
            (Func<IServiceProvider, Guid, string, string, bool, Guid?, Guid?, Task<SkillCommandResult>>)UpdateReference,
            "skill_reference_update",
            "Updates an existing skill reference's text content and automatic-loading setting."
        ),
        CreateFunction(
            (Func<IServiceProvider, Guid, string, bool, Guid?, Guid?, Task<SkillCommandResult>>)UpdateReferenceAutoLoad,
            "skill_reference_auto_load_update",
            "Changes whether an existing skill reference loads automatically without changing its content."
        ),
        CreateFunction(
            (Func<IServiceProvider, Guid, string, Guid?, Guid?, Task<SkillCommandResult>>)DeleteReference,
            "skill_reference_delete",
            "Deletes an existing text reference from a skill."
        ),
        CreateFunction(
            (Func<IServiceProvider, Guid, string, string, byte[], Guid?, Guid?, Task<SkillAttachmentAddedMcpResult>>)AddAttachment,
            "skill_attachment_add",
            "Adds a binary attachment to a skill. Content is supplied as base64-encoded bytes."
        ),
        CreateFunction(
            (Func<IServiceProvider, Guid, Guid, Guid?, Guid?, Task<SkillCommandResult>>)DeleteAttachment,
            "skill_attachment_delete",
            "Deletes an existing binary attachment from a skill."
        )
    ];

    private static AIFunction CreateFunction(
        Delegate method,
        string name,
        string description
    ) =>
        AIFunctionFactory.Create(
            method,
            new AIFunctionFactoryOptions
            {
                Name = name,
                Description = description,
                ConfigureParameterBinding = parameter =>
                    parameter.Name is "sessionId" or "memoryAggregateId"
                        ? new AIFunctionFactoryOptions.ParameterBindingOptions
                        {
                            ExcludeFromSchema = true
                        }
                        : default
            }
        );

    private static Task<List<SkillSummaryDto>> List(
        IServiceProvider services
    ) =>
        SkillMcpActionExecutor.ExecuteQuery<
            ListSkillsQuery,
            List<SkillSummaryDto>
        >(services, _ => { });

    private static async Task<string?> GetByName(
        IServiceProvider services,
        string name
    )
    {
        var summary = await SkillMcpActionExecutor.ExecuteQuery<
            GetSkillByNameQuery,
            SkillSummaryDto?
        >(
            services,
            query => query.Name = name
        );

        if (summary is null)
            return null;

        return await Get(services, summary.SkillId);
    }

    private static Task<SkillSearchResultsDto> Search(
        IServiceProvider services,
        [Description("A meaningful sentence describing what you need. Only the semantic vector match reads it.")]
        string query,
        [Description("Words that must all appear in a matching record. Every word is required, so pass only the distinctive terms, and include common words only when the exact wording matters. If semantic search is turned off, only these words are searched, and records with some of them follow those with all.")]
        List<string> keywords,
        int resultCount = SearchSkillContentQuery.DefaultResultCount
    ) =>
        SkillMcpActionExecutor.ExecuteQuery<
            SearchSkillContentQuery,
            SkillSearchResultsDto
        >(
            services,
            search =>
            {
                search.SearchText = query;
                search.Keywords = keywords;
                search.ResultCount = resultCount;
            }
        );

    private static async Task<string?> Get(
        IServiceProvider services,
        Guid skillId,
        uint orderNumber = 0
    )
    {
        var skill = await SkillMcpActionExecutor.ExecuteQuery<
            GetSkillQuery,
            SkillDto?
        >(
            services,
            query =>
            {
                query.SkillId = skillId;
                query.OrderNumber = orderNumber;
                query.IncludeAllReferences = false;
            }
        );

        return skill is null ? null : SkillTextFormatter.Format(skill);
    }

    private static Task<SkillCreatedCommandResult> Add(
        IServiceProvider services,
        string name,
        string description,
        string content,
        List<string>? tags = null,
        Dictionary<string, SkillReference2>? references = null,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        SkillMcpActionExecutor.ExecuteCommand<
            AddSkillCommand,
            SkillCreatedCommandResult
        >(
            services,
            command =>
            {
                command.Name = name;
                command.Description = description;
                command.Content = content;
                command.Tags = tags ?? [];
                command.References = references?.ToDictionary(
                    reference => reference.Key,
                    reference => new SkillReference2(
                        reference.Value.Content,
                        reference.Value.LoadAutomatically
                    ),
                    StringComparer.Ordinal
                ) ?? new Dictionary<string, SkillReference2>(
                    StringComparer.Ordinal
                );
                command.SessionId = sessionId.GetValueOrDefault();
                command.MemoryAggregateId = memoryAggregateId.GetValueOrDefault();
            }
        );

    private static Task<SkillCommandResult> Update(
        IServiceProvider services,
        Guid skillId,
        string name,
        string description,
        string content,
        List<string> tags,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        SkillMcpActionExecutor.ExecuteCommand<
            UpdateSkillCommand,
            SkillCommandResult
        >(
            services,
            command =>
            {
                command.SkillId = skillId;
                command.Name = name;
                command.Description = description;
                command.Content = content;
                command.Tags = tags;
                command.SessionId = sessionId.GetValueOrDefault();
                command.MemoryAggregateId = memoryAggregateId.GetValueOrDefault();
            }
        );

    private static Task<SkillCommandResult> SetUseScenarios(
        IServiceProvider services,
        Guid skillId,
        List<string> scenarios,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        SkillMcpActionExecutor.ExecuteCommand<
            SetSkillUseScenariosCommand,
            SkillCommandResult
        >(
            services,
            command =>
            {
                command.SkillId = skillId;
                command.Scenarios = scenarios;
                command.SessionId = sessionId.GetValueOrDefault();
                command.MemoryAggregateId = memoryAggregateId.GetValueOrDefault();
            }
        );

    private static Task<SkillCommandResult> Delete(
        IServiceProvider services,
        Guid skillId,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        SkillMcpActionExecutor.ExecuteCommand<
            DeleteSkillCommand,
            SkillCommandResult
        >(
            services,
            command =>
            {
                command.SkillId = skillId;
                command.SessionId = sessionId.GetValueOrDefault();
                command.MemoryAggregateId = memoryAggregateId.GetValueOrDefault();
            }
        );

    private static async Task<string?> GetReference(
        IServiceProvider services,
        Guid skillId,
        string relativePath,
        uint orderNumber = 0
    )
    {
        var skill = await SkillMcpActionExecutor.ExecuteQuery<
            GetSkillQuery,
            SkillDto?
        >(
            services,
            query =>
            {
                query.SkillId = skillId;
                query.OrderNumber = orderNumber;
                query.IncludeAllReferences = true;
            }
        );

        return skill is not null
            && skill.References.TryGetValue(
                relativePath,
                out var reference
            )
                ? SkillTextFormatter.FormatReference(relativePath, reference)
                : null;
    }

    private static Task<SkillCommandResult> AddReference(
        IServiceProvider services,
        Guid skillId,
        string relativePath,
        string content,
        bool loadAutomatically = false,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        SkillMcpActionExecutor.ExecuteCommand<
            AddSkillReferenceCommand,
            SkillCommandResult
        >(
            services,
            command =>
            {
                command.SkillId = skillId;
                command.RelativePath = relativePath;
                command.Content = content;
                command.LoadAutomatically = loadAutomatically;
                command.SessionId = sessionId.GetValueOrDefault();
                command.MemoryAggregateId = memoryAggregateId.GetValueOrDefault();
            }
        );

    private static Task<SkillCommandResult> UpdateReference(
        IServiceProvider services,
        Guid skillId,
        string relativePath,
        string content,
        bool loadAutomatically = false,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        SkillMcpActionExecutor.ExecuteCommand<
            UpdateSkillReferenceCommand,
            SkillCommandResult
        >(
            services,
            command =>
            {
                command.SkillId = skillId;
                command.RelativePath = relativePath;
                command.Content = content;
                command.LoadAutomatically = loadAutomatically;
                command.SessionId = sessionId.GetValueOrDefault();
                command.MemoryAggregateId = memoryAggregateId.GetValueOrDefault();
            }
        );

    private static Task<SkillCommandResult> DeleteReference(
        IServiceProvider services,
        Guid skillId,
        string relativePath,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        SkillMcpActionExecutor.ExecuteCommand<
            DeleteSkillReferenceCommand,
            SkillCommandResult
        >(
            services,
            command =>
            {
                command.SkillId = skillId;
                command.RelativePath = relativePath;
                command.SessionId = sessionId.GetValueOrDefault();
                command.MemoryAggregateId = memoryAggregateId.GetValueOrDefault();
            }
        );

    private static Task<SkillCommandResult> UpdateReferenceAutoLoad(
        IServiceProvider services,
        Guid skillId,
        string relativePath,
        bool loadAutomatically,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        SkillMcpActionExecutor.ExecuteCommand<
            UpdateSkillReferenceAutoLoadCommand,
            SkillCommandResult
        >(
            services,
            command =>
            {
                command.SkillId = skillId;
                command.RelativePath = relativePath;
                command.LoadAutomatically = loadAutomatically;
                command.SessionId = sessionId.GetValueOrDefault();
                command.MemoryAggregateId = memoryAggregateId.GetValueOrDefault();
            }
        );

    private static async Task<SkillAttachmentAddedMcpResult> AddAttachment(
        IServiceProvider services,
        Guid skillId,
        string name,
        string fileType,
        byte[] content,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    )
    {
        var attachment = new Attachment
        {
            Id = FileId.New(),
            Name = name,
            Size = content.LongLength,
            FileType = fileType,
            Extension = Path
                .GetExtension(name)
                .TrimStart('.')
        };
        var result = await SkillMcpActionExecutor.ExecuteCommand<
            AddSkillAttachmentCommand,
            SkillCommandResult
        >(
            services,
            command =>
            {
                command.SkillId = skillId;
                command.Attachment = attachment;
                command.Bytes = content;
                command.SessionId = sessionId.GetValueOrDefault();
                command.MemoryAggregateId = memoryAggregateId.GetValueOrDefault();
            }
        );

        return new SkillAttachmentAddedMcpResult(
            result.Status,
            AttachmentDto.FromModel(attachment)
        );
    }

    private static Task<SkillCommandResult> DeleteAttachment(
        IServiceProvider services,
        Guid skillId,
        Guid attachmentId,
        Guid? sessionId = null,
        Guid? memoryAggregateId = null
    ) =>
        SkillMcpActionExecutor.ExecuteCommand<
            DeleteSkillAttachmentCommand,
            SkillCommandResult
        >(
            services,
            command =>
            {
                command.SkillId = skillId;
                command.AttachmentId =
                    FileId.FromDatabaseGuid(attachmentId);
                command.SessionId = sessionId.GetValueOrDefault();
                command.MemoryAggregateId = memoryAggregateId.GetValueOrDefault();
            }
        );
}
