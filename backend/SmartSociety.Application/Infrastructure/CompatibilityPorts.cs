using SmartSociety.Domain.Auditing;

namespace SmartSociety.Application.Infrastructure;

public interface IClock
{
    DateTimeOffset UtcNow { get; }

    CivilDate IndiaToday();
}

public interface IAuditWriter
{
    void Stage(AuditEvent auditEvent);
}

public interface IUnitOfWork
{
    bool HasPendingWrites { get; }

    Task BeginAsync(CancellationToken cancellationToken);

    Task CommitAsync(CancellationToken cancellationToken);

    Task RollbackAsync(CancellationToken cancellationToken);
}
