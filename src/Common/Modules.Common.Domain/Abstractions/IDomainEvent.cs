using MediatR;

namespace Modules.Common.Domain.Abstractions;

public interface IDomainEvent : INotification
{
    Guid EventId { get; }

    DateTime OccurredAtUtc { get; }
}
