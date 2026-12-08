namespace Modules.Common.Infrastructure.Abstractions;

public interface ICurrentActorAccessor
{
    string ActorIdentifier { get; }
}
