namespace Microsoft.Extensions.DependencyInjection;

using Cirreum;
using Cirreum.Clock;
using Cirreum.Invocation;
using Cirreum.Invocation.Host;
using Cirreum.Security;
using Microsoft.Extensions.DependencyInjection.Extensions;

/// <summary>
/// Registration of the services a Cirreum console application runs on.
/// </summary>
public static class HostingExtensions {

	/// <summary>
	/// Adds host invocation, user state, the clock and the local file system.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The <paramref name="services"/> instance.</returns>
	public static IServiceCollection AddCoreServices(this IServiceCollection services) {

		//
		// Invocation context and the user state read from it
		//
		services
			.TryAddSingleton<IInvocationContextAccessor, InvocationContextAccessor>();
		services
			.AddScoped<IUserStateAccessor, UserStateAccessor>();
		services
			.TryAddSingleton<IAuthenticationBoundaryResolver, DefaultAuthenticationBoundaryResolver>();

		//
		// Host invocations. The host scheme is declared as a machine scheme through the same
		// registration record the authentication providers file.
		//
		services
			.TryAddSingleton<IHostInvocationFactory, HostInvocationFactory>();
		services
			.AddOptions<HostInvocationFactoryOptions>()
			.BindConfiguration("Cirreum:Invocation:Host");
		services
			.AddSingleton(new SchemeClaimAuthorityRegistration(
				HostInvocationDefaults.Scheme,
				SubjectKind.Machine,
				ClaimAuthority.Unspecified,
				ClaimAuthority.Unspecified));

		//
		// DateTime/Clock
		//
		services
			.TryAddSingleton(TimeProvider.System);
		services
			.TryAddSingleton<IDateTimeClock, DateTimeService>();

		//
		// File System
		//
		services
			.AddTransient<ICsvFileBuilder, CsvFileBuilder>()
			.AddTransient<ICsvFileReader, CsvFileReader>()
			.AddTransient<IFileSystem, LocalFileSystem>();

		return services;

	}

}
