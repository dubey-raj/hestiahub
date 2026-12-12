using SmartSociety.Domain.Auditing;

namespace SmartSociety.Application.Auditing;

public interface IAuditWriter
{
    // The caller must commit the staged event with its operation in the same unit of work.
    void Stage(AuditEvent auditEvent);
}
