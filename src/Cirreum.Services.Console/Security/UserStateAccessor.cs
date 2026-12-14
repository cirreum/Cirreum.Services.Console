namespace Cirreum.Security;

using Cirreum.Invocation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Resolves the <see cref="IUserState"/> of the current invocation. Within a host invocation
/// that is the host, a machine subject; with no invocation current it is anonymous.
/// </summary>
sealed class UserStateAccessor(
	IInvocationContextAccessor invocationAccessor,
	IHostEnvironment environment
) : IUserStateAccessor {

	private const string UserContextKey = "__Cirreum_Context_UserState";

	private static readonly IUserState AnonymousUserInstance = new ConsoleUserState();
	private static readonly ValueTask<IUserState> AnonymousUserValueTaskInstance = new(AnonymousUserInstance);

	public ValueTask<IUserState> GetUserState() {

		var invocation = invocationAccessor.Current;
		if (invocation is null) {
			return AnonymousUserValueTaskInstance;
		}

		if (invocation.Items.TryGetValue(UserContextKey, out var existing)
			&& existing is IUserState cached) {
			return new ValueTask<IUserState>(cached);
		}

		var principal = invocation.User;
		if (principal?.Identity?.IsAuthenticated is not true) {
			invocation.Items[UserContextKey] = AnonymousUserInstance;
			return AnonymousUserValueTaskInstance;
		}

		// Only the host scheme is known here. A context some other code set is taken as it is,
		// with no claim about what kind of subject it carries.
		var subjectKind = invocation.AuthenticatedScheme == HostInvocationDefaults.Scheme
			? SubjectKind.Machine
			: SubjectKind.Unknown;

		var user = new ConsoleUserState();
		user.SetAuthenticatedPrincipal(principal, subjectKind, environment.IsDevelopment());

		var boundary = invocation.Services.GetService<IAuthenticationBoundaryResolver>() is { } resolver
			? resolver.Resolve(user, invocation.EffectiveScheme)
			: AuthenticationBoundary.None;
		user.SetResolvedAuthenticationBoundary(boundary);

		invocation.Items[UserContextKey] = user;

		return new ValueTask<IUserState>(user);

	}

}
