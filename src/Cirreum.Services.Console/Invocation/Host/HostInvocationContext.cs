namespace Cirreum.Invocation.Host;

using Cirreum.Invocation.Connections;
using System.Security.Claims;

/// <summary>
/// The <see cref="IInvocationContext"/> of one host invocation.
/// </summary>
internal sealed class HostInvocationContext(
	ClaimsPrincipal user,
	IDictionary<object, object?> items,
	IServiceProvider services,
	string invocationSource,
	CancellationToken aborted
) : IInvocationContext {

	public ClaimsPrincipal User { get; } = user;

	public IDictionary<object, object?> Items { get; } = items;

	public IServiceProvider Services { get; } = services;

	public CancellationToken Aborted { get; } = aborted;

	public string InvocationSource { get; } = invocationSource;

	public IInvocationConnection? Connection => null;

}
