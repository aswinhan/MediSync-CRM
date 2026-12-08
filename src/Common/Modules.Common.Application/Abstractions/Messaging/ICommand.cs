using MediatR;
using Modules.Common.Domain.Primitives;

namespace Modules.Common.Application.Abstractions.Messaging;

public interface ICommand : IRequest<Result>
{
}

public interface ICommand<TResponse> : IRequest<Result<TResponse>>
{
}
