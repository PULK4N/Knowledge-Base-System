using EmbeddingModule;
using EventSourcing.Shared.Interfaces;
using EventSourcing.Shared.Models;
using FeatureModule.Domain;
using FeatureModule.Domain.Models;
using FeatureModule.Persistence.Interfaces;
using SharedModule.Constants;

namespace FeatureModule.Persistence;

public sealed class FeatureRecordSearchProjector(
    IProjectionEmbeddingGenerator embeddingGenerator,
    IFeatureSearchProjectionWriter projectionWriter
) : IProjector
{
    public async Task Update(List<StateInfo> stateInfos)
    {
        var featureStates = stateInfos
            .Where(stateInfo => stateInfo.StateData is FeatureStateData)
            .Select(
                stateInfo => new
                {
                    Feature = (FeatureStateData)stateInfo.StateData,
                    stateInfo.LastUpdateTimestamp
                }
            )
            .ToList();
        var features = featureStates.Select(state => state.Feature).ToList();
        var chunks = features
            .Where(feature => !feature.IsDeleted)
            .SelectMany(
                feature => FeatureRecordMarkdownCompiler
                    .Compile(feature)
                    .SelectMany(
                        record => EmbeddingTextChunker
                            .Split(record.Markdown)
                            .Select(
                                (text, chunkIndex) => new PendingDocument(
                                    feature.Id,
                                    feature.ProjectId,
                                    feature.Name,
                                    record.RecordId,
                                    record.RecordType,
                                    record.Title,
                                    record.SourceType,
                                    record.SourceReference,
                                    record.CreatedAt,
                                    record.UpdatedAt,
                                    chunkIndex,
                                    text
                                )
                            )
                    )
            )
            .ToList();
        var globalOnlyChunks = featureStates
            .Where(state => !state.Feature.IsDeleted)
            .SelectMany(
                state => CompileGlobalOnlyChunks(
                    state.Feature,
                    state.LastUpdateTimestamp
                )
            )
            .ToList();
        var embeddingTexts = chunks
            .Select(chunk => new PendingEmbeddingText(chunk.FeatureAggregateId, chunk.EmbeddingText))
            .Concat(
                globalOnlyChunks.Select(
                    chunk => new PendingEmbeddingText(chunk.FeatureAggregateId, chunk.EmbeddingText)
                )
            )
            .ToList();
        var embeddings = await embeddingGenerator.Generate(
            embeddingTexts.Select(pending => pending.Text).ToList()
        );
        var documents = chunks
            .Select(
                (chunk, index) => new FeatureRecordSearchDocument(
                    chunk.FeatureAggregateId,
                    chunk.FeatureName,
                    chunk.RecordId,
                    chunk.RecordType,
                    chunk.Title,
                    chunk.SourceType,
                    chunk.SourceReference,
                    chunk.UpdatedAt,
                    chunk.ChunkIndex,
                    chunk.Text,
                    embeddings[index]
                )
            )
            .ToList();

        var globalDocuments = chunks
            .Select(
                (chunk, index) => ToKnowledgeDocument(
                    chunk,
                    embeddings[index]
                )
            )
            .Concat(
                globalOnlyChunks.Select(
                    (chunk, index) => new KnowledgeSearchDocument(
                        KnowledgeSearchOwnerTypes.Feature,
                        chunk.FeatureAggregateId,
                        chunk.SourceType,
                        chunk.SourceKey,
                        chunk.ChunkIndex,
                        chunk.Timestamp,
                        chunk.Metadata,
                        chunk.SearchableMetadata,
                        chunk.Text,
                        embeddings[chunks.Count + index]
                    )
                )
            )
            .ToList();
        var aggregateIds = features
            .Select(feature => feature.Id)
            .Distinct()
            .ToList();
        await projectionWriter.Write(
            new FeatureSearchProjectionBatch(
                aggregateIds,
                documents,
                globalDocuments,
                PendingEmbeddingBatch.Create(
                    nameof(FeatureRecordSearchProjector),
                    StateMachineIds.Features,
                    aggregateIds,
                    embeddingTexts,
                    embeddings
                )
            )
        );
    }

    private static KnowledgeSearchDocument ToKnowledgeDocument(
        PendingDocument chunk,
        System.Collections.Immutable.ImmutableArray<float> embedding
    ) =>
        new(
            KnowledgeSearchOwnerTypes.Feature,
            chunk.FeatureAggregateId,
            KnowledgeSearchSourceTypes.FeatureRecord,
            chunk.RecordId.ToString("N"),
            chunk.ChunkIndex,
            chunk.UpdatedAt,
            KnowledgeSearchMetadata.Create(new Dictionary<string, object?>
            {
                ["featureId"] = chunk.FeatureAggregateId.Value.ToString(),
                ["projectId"] = chunk.ProjectId.Value.ToString(),
                ["featureName"] = chunk.FeatureName,
                ["recordId"] = chunk.RecordId.ToString(),
                ["recordType"] = chunk.RecordType,
                ["title"] = chunk.Title,
                ["sourceType"] = chunk.SourceType,
                ["sourceReference"] = chunk.SourceReference,
                ["createdAt"] = chunk.CreatedAt,
                ["updatedAt"] = chunk.UpdatedAt
            }),
            $"{chunk.FeatureName} {chunk.RecordType} {chunk.Title} {chunk.SourceType} {chunk.SourceReference}",
            chunk.Text,
            embedding
        );

    private static List<PendingGlobalDocument> CompileGlobalOnlyChunks(
        FeatureStateData feature,
        DateTime lastUpdateTimestamp
    )
    {
        var chunks = new List<PendingGlobalDocument>();
        AddChunks(
            chunks,
            feature,
            KnowledgeSearchSourceTypes.Feature,
            "overview",
            lastUpdateTimestamp,
            KnowledgeSearchMetadata.Create(new Dictionary<string, object?>
            {
                ["featureId"] = feature.Id.Value.ToString(),
                ["featureName"] = feature.Name,
                ["projectId"] = feature.ProjectId.Value.ToString(),
                ["updatedAt"] = lastUpdateTimestamp
            }),
            $"# {feature.Name}\n\n## Summary\n\n{feature.Summary}\n\n"
                + $"## Status\n\n{feature.Status}"
        );

        foreach (var plan in feature.Plans)
        {
            AddChunks(
                chunks,
                feature,
                KnowledgeSearchSourceTypes.FeaturePlan,
                plan.Id.Value.ToString("N"),
                plan.UpdatedAt,
                KnowledgeSearchMetadata.Create(new Dictionary<string, object?>
                {
                    ["featureId"] = feature.Id.Value.ToString(),
                    ["projectId"] = feature.ProjectId.Value.ToString(),
                    ["featureName"] = feature.Name,
                    ["planId"] = plan.Id.Value.ToString(),
                    ["title"] = plan.Title,
                    ["contentType"] = plan.ContentType.ToString(),
                    ["status"] = plan.Status.ToString(),
                    ["additionalInfo"] = plan.AdditionalInfo,
                    ["branches"] = plan.Branches
                        .Select(branch => branch.Name)
                        .ToList(),
                    ["createdAt"] = plan.CreatedAt,
                    ["updatedAt"] = plan.UpdatedAt
                }),
                string.IsNullOrWhiteSpace(plan.AdditionalInfo)
                    ? $"# {plan.Title}\n\n{plan.Content}"
                    : $"# {plan.Title}\n\n{plan.AdditionalInfo}\n\n{plan.Content}"
            );
        }

        return chunks;
    }

    private static void AddChunks(
        List<PendingGlobalDocument> chunks,
        FeatureStateData feature,
        string sourceType,
        string sourceKey,
        DateTime? timestamp,
        System.Text.Json.JsonElement metadata,
        string markdown
    )
    {
        chunks.AddRange(
            EmbeddingTextChunker.Split(markdown).Select(
                (text, chunkIndex) => new PendingGlobalDocument(
                    feature.Id,
                    feature.Name,
                    sourceType,
                    sourceKey,
                    chunkIndex,
                    timestamp,
                    metadata,
                    $"{feature.Name} {sourceType}",
                    text
                )
            )
        );
    }

    private sealed record PendingDocument(
        AggregateId FeatureAggregateId,
        AggregateId ProjectId,
        string FeatureName,
        Guid RecordId,
        string RecordType,
        string Title,
        string SourceType,
        string SourceReference,
        DateTime CreatedAt,
        DateTime UpdatedAt,
        int ChunkIndex,
        string Text
    )
    {
        public string EmbeddingText =>
            $"Feature: {FeatureName}\nRecord type: {RecordType}\n"
            + $"Record: {Title}\nSource type: {SourceType}\n"
            + $"Source: {SourceReference}\n\n{Text}";
    }

    private sealed record PendingGlobalDocument(
        AggregateId FeatureAggregateId,
        string FeatureName,
        string SourceType,
        string SourceKey,
        int ChunkIndex,
        DateTime? Timestamp,
        System.Text.Json.JsonElement Metadata,
        string SearchableMetadata,
        string Text
    )
    {
        public string EmbeddingText =>
            $"Feature: {FeatureName}\nType: {SourceType}\n\n{Text}";
    }
}
