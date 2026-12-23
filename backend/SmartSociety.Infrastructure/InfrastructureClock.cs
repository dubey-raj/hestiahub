using SmartSociety.Application.Infrastructure;

namespace SmartSociety.Infrastructure;

public sealed class InfrastructureClock(TimeProvider timeProvider) : IClock
{
    public DateTimeOffset UtcNow => timeProvider.GetUtcNow();

    public CivilDate IndiaToday() =>
        CivilDateWorkflows.IndiaToday(UtcNow);
}
