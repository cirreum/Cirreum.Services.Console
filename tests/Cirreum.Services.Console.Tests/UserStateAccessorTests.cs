namespace Cirreum.Services.Console.Tests;

using Cirreum.Authentication;
using Cirreum.Invocation;
using Cirreum.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Security.Claims;

public class UserStateAccessorTests {

	private static IHostEnvironment Environment(string name = "Production") {
		var environment = Substitute.For<IHostEnvironment>();
		environment.EnvironmentName.Returns(name);
		return environment;
	}

	[Fact]
	public async Task OutsideAnInvocation_TheUserIsAnonymous() {
		var accessor = new InvocationContextAccessor();

		var user = await new UserStateAccessor(accessor, Environment()).GetUserState();

		user.IsAuthenticated.Should().BeFalse();
		user.SubjectKind.Should().Be(SubjectKind.Unknown);
	}

	[Fact]
	public async Task InsideAHostInvocation_TheUserIsTheHost_AsAMachine() {
		var (factory, accessor, _) = HostInvocationFactoryTests.CreateFactory(appName: "Acme.Jobs");
		await using var invocation = factory.Begin(new() { Roles = ["System"] });

		var user = await new UserStateAccessor(accessor, Environment()).GetUserState();

		user.IsAuthenticated.Should().BeTrue();
		user.SubjectKind.Should().Be(SubjectKind.Machine);
		user.Id.Should().Be("Acme.Jobs");
		user.Name.Should().Be("Acme.Jobs");
		user.Principal.IsInRole("System").Should().BeTrue();
		user.IsApplicationUserLoaded.Should().BeTrue();
		user.ApplicationUser.Should().BeNull();
	}

	[Fact]
	public async Task TheHostIsAMachine_WithNoSchemeMapRegistered() {
		// A console application has no authentication track, so nothing registers a scheme map.
		var (factory, accessor, _) = HostInvocationFactoryTests.CreateFactory();
		await using var invocation = factory.Begin();

		invocation.Context.Services.GetService<ISchemeClaimAuthorityMap>().Should().BeNull();
		var user = await new UserStateAccessor(accessor, Environment()).GetUserState();

		user.SubjectKind.Should().Be(SubjectKind.Machine);
	}

	[Fact]
	public async Task TheUserState_IsBuiltOncePerInvocation() {
		var (factory, accessor, _) = HostInvocationFactoryTests.CreateFactory();
		var userStates = new UserStateAccessor(accessor, Environment());
		IUserState first;
		await using (var one = factory.Begin()) {
			first = await userStates.GetUserState();
			(await userStates.GetUserState()).Should().BeSameAs(first);
		}
		await using var two = factory.Begin();

		(await userStates.GetUserState()).Should().NotBeSameAs(first);
	}

	[Fact]
	public async Task AfterTheInvocationEnds_TheUserIsAnonymousAgain() {
		var (factory, accessor, _) = HostInvocationFactoryTests.CreateFactory();
		var userStates = new UserStateAccessor(accessor, Environment());
		await using (var invocation = factory.Begin()) {
			(await userStates.GetUserState()).IsAuthenticated.Should().BeTrue();
		}

		(await userStates.GetUserState()).IsAuthenticated.Should().BeFalse();
	}

	[Fact]
	public async Task TheBoundary_ComesFromTheRegisteredResolver() {
		var (factory, accessor, _) = HostInvocationFactoryTests.CreateFactory(
			configureServices: s => s.AddSingleton<IAuthenticationBoundaryResolver, DefaultAuthenticationBoundaryResolver>());
		await using var invocation = factory.Begin();

		var user = await new UserStateAccessor(accessor, Environment()).GetUserState();

		user.IsAuthenticationBoundaryResolved.Should().BeTrue();
		user.AuthenticationBoundary.Should().Be(AuthenticationBoundary.Global);
	}

	[Fact]
	public async Task TheBoundary_IsNone_WithNoResolver() {
		var (factory, accessor, _) = HostInvocationFactoryTests.CreateFactory();
		await using var invocation = factory.Begin();

		var user = await new UserStateAccessor(accessor, Environment()).GetUserState();

		user.AuthenticationBoundary.Should().Be(AuthenticationBoundary.None);
	}

	[Fact]
	public async Task AddCoreServices_GivesTheHostTheDefaultBoundary() {
		var services = new ServiceCollection();
		services.AddCoreServices();
		services.AddSingleton(Environment());
		var lifetime = Substitute.For<IHostApplicationLifetime>();
		services.AddSingleton(lifetime);
		services.AddSingleton<Microsoft.Extensions.Configuration.IConfiguration>(
			new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
		await using var provider = services.BuildServiceProvider();

		await using var invocation = provider.GetRequiredService<IHostInvocationFactory>().Begin();
		var user = await invocation.Context.Services.GetRequiredService<IUserStateAccessor>().GetUserState();

		user.SubjectKind.Should().Be(SubjectKind.Machine);
		user.AuthenticationBoundary.Should().Be(AuthenticationBoundary.Global);
	}

	[Fact]
	public async Task AContextOnAnotherScheme_IsNotCalledAMachine() {
		// Only the host scheme is known here. A context some other code set carries no claim
		// about its subject.
		var accessor = new InvocationContextAccessor();
		var foreign = Substitute.For<IInvocationContext>();
		foreign.User.Returns(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "u-1")], "Other")));
		foreign.Items.Returns(new Dictionary<object, object?> {
			[AuthenticationContextKeys.AuthenticatedScheme] = "Other"
		});
		foreign.Services.Returns(new ServiceCollection().BuildServiceProvider());
		accessor.Set(foreign);

		try {
			var user = await new UserStateAccessor(accessor, Environment()).GetUserState();

			user.IsAuthenticated.Should().BeTrue();
			user.SubjectKind.Should().Be(SubjectKind.Unknown);
		} finally {
			accessor.Clear();
		}
	}

	[Fact]
	public async Task AnUnauthenticatedContext_IsAnonymous() {
		var accessor = new InvocationContextAccessor();
		var foreign = Substitute.For<IInvocationContext>();
		foreign.User.Returns(new ClaimsPrincipal(new ClaimsIdentity()));
		foreign.Items.Returns(new Dictionary<object, object?>());
		accessor.Set(foreign);

		try {
			var user = await new UserStateAccessor(accessor, Environment()).GetUserState();

			user.IsAuthenticated.Should().BeFalse();
		} finally {
			accessor.Clear();
		}
	}

}
