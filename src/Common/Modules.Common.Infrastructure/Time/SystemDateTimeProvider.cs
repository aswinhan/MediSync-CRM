using Modules.Common.Application.Abstractions.Time;

namespace Modules.Common.Infrastructure.Time;

public sealed class SystemDateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow => DateTime.UtcNow;
}
