namespace SmartSociety.Application.Documents;

public sealed record StoredDocument(
    Guid Id, string FileName, string MediaType, long Size, string OwnerType, Guid OwnerId);

public sealed record DocumentDownload(
    string FileName, string MediaType, Stream Content, long Size);

public interface IDocumentStore
{
    Task<StoredDocument> StoreAsync(
        string actorId, string traceId, Guid societyId, string ownerType, Guid ownerId,
        string fileName, string mediaType, long size, Stream content,
        CancellationToken cancellationToken);
    Task<DocumentDownload?> OpenAsync(
        Guid societyId, Guid documentId, CancellationToken cancellationToken);
}
