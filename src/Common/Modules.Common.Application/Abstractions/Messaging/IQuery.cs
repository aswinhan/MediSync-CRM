using MediatR;
using Modules.Common.Domain.Primitives;

namespace Modules.Common.Application.Abstractions.Messaging;

public interface IQuery<TResponse> : IRequest<Result<TResponse>>
{
}
