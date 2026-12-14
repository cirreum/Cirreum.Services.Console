namespace Cirreum.Invocation.Host;

using Cirreum.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using System.Security.Claims;

/// <summary>
/// Creates host invocations for a console application. Every invocation runs as the host:
/// a principal named for the application, on the <see cref="HostInvocationDefaults.Scheme"/>
/// scheme, with the roles it is given.
/// </summary>
internal sealed class HostInvocationFactory(
	IInvocationContextAccessor accessor,
	IServiceScopeFactory scopeFactory,
	IHostApplicationLifetime lifetime,
	IHostEnvironment environment,
	IOptions<HostInvocationFactoryOptions> options
) : IHostInvocationFactory {

	internal const string NestedMessage =
		"An invocation is already current on this async flow; a host invocation never runs inside " +
		"another invocation. Detach the work with ExecutionContext.SuppressFlow() before queuing it, " +
		"or call IHostInvocationFactory.StartDetached.";

	internal const string UserNotSupportedMessage =
		"HostInvocationOptions.User is not supported in a console application: no caller is " +
		"authenticated here, so every invocation runs as the host. Leave it null.";

	/// <inheritdoc />
	/// <exception cref="InvalidOperationException">An invocation is already current.</exception>
	/// <exception cref="NotSupportedException">
	/// <see cref="HostInvocationOptions.User"/> is set.
	/// </exception>
	public IHostInvocation Begin(HostInvocationOptions? options = null) {

		if (accessor.Current is not null) {
			throw new InvalidOperationException(NestedMessage);
		}

		options ??= new HostInvocationOptions();

		if (options.User is not null) {
			throw new NotSupportedException(UserNotSupportedMessage);
		}

		var roles = options.Roles ?? this.Options.DefaultRoles;
		var user = CreateHostPrincipal(environment.ApplicationName, roles);

		var items = new Dictionary<object, object?> {
			[AuthenticationContextKeys.AuthenticatedScheme] = HostInvocationDefaults.Scheme
		};

		var aborted = CancellationTokenSource.CreateLinkedTokenSource(
			lifetime.ApplicationStopping,
			options.CancellationToken);

		var scope = scopeFactory.CreateAsyncScope();

		var context = new HostInvocationContext(
			user,
			items,
			scope.ServiceProvider,
			options.Source,
			aborted.Token);

		accessor.Set(context);

		return new HostInvocation(context, accessor, scope, aborted);

	}

	private HostInvocationFactoryOptions Options => options.Value;

	private static ClaimsPrincipal CreateHostPrincipal(string appName, IReadOnlyList<string> roles) {

		var identity = new ClaimsIdentity(HostInvocationDefaults.Scheme);
		identity.AddClaim(new Claim("sub", appName));
		identity.AddClaim(new Claim("name", appName));

		foreach (var role in roles) {
			if (!string.IsNullOrWhiteSpace(role)) {
				identity.AddClaim(new Claim(identity.RoleClaimType, role));
			}
		}

		return new ClaimsPrincipal(identity);

	}

}
