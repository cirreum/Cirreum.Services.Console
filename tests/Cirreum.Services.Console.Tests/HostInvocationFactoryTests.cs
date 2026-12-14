namespace Cirreum.Services.Console.Tests;

using Cirreum.Authentication;
using Cirreum.Invocation;
using Cirreum.Invocation.Host;
using Cirreum.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Security.Claims;

// The behaviours of IHostInvocationFactory that hold in any host. The lifecycle and
// host-principal tests are the same ones Cirreum.Services.Server runs against its factory.
public class HostInvocationFactoryTests {

	private sealed class ScopedMarker : IDisposable {
		public bool Disposed { get; private set; }
		public void Dispose() => this.Disposed = true;
	}

	internal static (HostInvocationFactory Factory, InvocationContextAccessor Accessor, CancellationTokenSource Stopping) CreateFactory(
		IReadOnlyList<string>? defaultRoles = null,
		Action<IServiceCollection>? configureServices = null,
		string appName = "Test.Host") {

		var services = new ServiceCollection();
		services.AddScoped<ScopedMarker>();
		configureServices?.Invoke(services);
		var provider = services.BuildServiceProvider();

		var stopping = new CancellationTokenSource();
		var lifetime = Substitute.For<IHostApplicationLifetime>();
		lifetime.ApplicationStopping.Returns(stopping.Token);

		var environment = Substitute.For<IHostEnvironment>();
		environment.ApplicationName.Returns(appName);

		var accessor = new InvocationContextAccessor();
		var options = Microsoft.Extensions.Options.Options.Create(new HostInvocationFactoryOptions {
			DefaultRoles = defaultRoles ?? []
		});

		return (new HostInvocationFactory(accessor, provider.GetRequiredService<IServiceScopeFactory>(), lifetime, environment, options), accessor, stopping);
	}

	// Lifecycle
	// -------------------------------------------------------------

	[Fact]
	public async Task Begin_SetsCurrent_AndDisposeClearsIt() {
		var (factory, accessor, _) = CreateFactory();

		var invocation = factory.Begin();
		accessor.Current.Should().BeSameAs(invocation.Context);

		await invocation.DisposeAsync();
		accessor.Current.Should().BeNull();
	}

	[Fact]
	public async Task Begin_CreatesAScope_ThatDisposeReleases() {
		var (factory, _, _) = CreateFactory();

		var invocation = factory.Begin();
		var marker = invocation.Context.Services.GetRequiredService<ScopedMarker>();
		marker.Disposed.Should().BeFalse();

		await invocation.DisposeAsync();
		marker.Disposed.Should().BeTrue();
	}

	[Fact]
	public async Task Dispose_IsIdempotent() {
		var (factory, accessor, _) = CreateFactory();
		var invocation = factory.Begin();

		await invocation.DisposeAsync();
		await invocation.DisposeAsync();

		accessor.Current.Should().BeNull();
	}

	[Fact]
	public async Task Begin_Throws_WhenAnInvocationIsCurrent() {
		var (factory, _, _) = CreateFactory();
		await using var outer = factory.Begin();

		var act = () => factory.Begin();

		act.Should().Throw<InvalidOperationException>()
			.WithMessage("*SuppressFlow*")
			.WithMessage("*StartDetached*");
	}

	[Fact]
	public async Task Begin_InsideStartDetached_DoesNotNest() {
		var (factory, accessor, _) = CreateFactory();
		await using var outer = factory.Begin();
		IInvocationContext? inner = null;

		await factory.StartDetached(ctx => { inner = ctx; return Task.CompletedTask; });

		inner.Should().NotBeNull().And.NotBeSameAs(outer.Context);
		accessor.Current.Should().BeSameAs(outer.Context);
	}

	[Fact]
	public async Task SequentialInvocations_EachGetTheirOwnScope() {
		var (factory, _, _) = CreateFactory();
		ScopedMarker first;
		await using (var one = factory.Begin()) {
			first = one.Context.Services.GetRequiredService<ScopedMarker>();
		}
		await using var two = factory.Begin();

		two.Context.Services.GetRequiredService<ScopedMarker>().Should().NotBeSameAs(first);
	}

	[Fact]
	public async Task Aborted_FiresOnApplicationStopping() {
		var (factory, _, stopping) = CreateFactory();
		await using var invocation = factory.Begin();

		invocation.Context.Aborted.IsCancellationRequested.Should().BeFalse();
		await stopping.CancelAsync();
		invocation.Context.Aborted.IsCancellationRequested.Should().BeTrue();
	}

	[Fact]
	public async Task Aborted_FiresOnCallerToken() {
		var (factory, _, _) = CreateFactory();
		using var caller = new CancellationTokenSource();
		await using var invocation = factory.Begin(new() { CancellationToken = caller.Token });

		await caller.CancelAsync();
		invocation.Context.Aborted.IsCancellationRequested.Should().BeTrue();
	}

	[Fact]
	public async Task Context_HasNoConnection_AndDefaultsToHostSource() {
		var (factory, _, _) = CreateFactory();
		await using var invocation = factory.Begin();

		invocation.Context.Connection.Should().BeNull();
		invocation.Context.InvocationSource.Should().Be(InvocationSources.Host);
	}

	[Fact]
	public async Task Context_UsesSuppliedSource() {
		var (factory, _, _) = CreateFactory();
		await using var invocation = factory.Begin(new() { Source = InvocationSources.Timer });

		invocation.Context.InvocationSource.Should().Be(InvocationSources.Timer);
	}

	// Host principal
	// -------------------------------------------------------------

	[Fact]
	public async Task HostPrincipal_NamesTheApplication_OnTheHostScheme() {
		var (factory, _, _) = CreateFactory(appName: "Acme.Jobs");
		await using var invocation = factory.Begin();

		var user = invocation.Context.User;
		user.Identity!.IsAuthenticated.Should().BeTrue();
		user.Identity.AuthenticationType.Should().Be(HostInvocationDefaults.Scheme);
		ClaimsHelper.ResolveId(user).Should().Be("Acme.Jobs");
		ClaimsHelper.ResolveName(user).Should().Be("Acme.Jobs");
		invocation.Context.AuthenticatedScheme.Should().Be(HostInvocationDefaults.Scheme);
		invocation.Context.OriginScheme.Should().BeNull();
	}

	[Fact]
	public async Task HostPrincipal_IsMintedPerInvocation() {
		var (factory, _, _) = CreateFactory();
		ClaimsPrincipal first;
		await using (var one = factory.Begin()) {
			first = one.Context.User;
		}
		await using var two = factory.Begin();

		two.Context.User.Should().NotBeSameAs(first);
	}

	[Fact]
	public async Task HostPrincipal_MintsNoRoles_ByDefault() {
		var (factory, _, _) = CreateFactory();
		await using var invocation = factory.Begin();

		ClaimsHelper.ResolveRoles(invocation.Context.User).Should().BeEmpty();
	}

	[Fact]
	public async Task HostPrincipal_MintsConfiguredDefaultRoles_WhenCallSuppliesNull() {
		var (factory, _, _) = CreateFactory(defaultRoles: ["System"]);
		await using var invocation = factory.Begin();

		invocation.Context.User.IsInRole("System").Should().BeTrue();
	}

	[Fact]
	public async Task HostPrincipal_CallRolesReplaceDefaults() {
		var (factory, _, _) = CreateFactory(defaultRoles: ["System"]);
		await using var invocation = factory.Begin(new() { Roles = ["Importer"] });

		invocation.Context.User.IsInRole("Importer").Should().BeTrue();
		invocation.Context.User.IsInRole("System").Should().BeFalse();
	}

	[Fact]
	public async Task HostPrincipal_EmptyCallRoles_MintNone_EvenWithDefaults() {
		var (factory, _, _) = CreateFactory(defaultRoles: ["System"]);
		await using var invocation = factory.Begin(new() { Roles = [] });

		ClaimsHelper.ResolveRoles(invocation.Context.User).Should().BeEmpty();
	}

	[Fact]
	public async Task HostPrincipal_SkipsBlankRoles() {
		var (factory, _, _) = CreateFactory();
		await using var invocation = factory.Begin(new() { Roles = ["", " ", "Importer"] });

		ClaimsHelper.ResolveRoles(invocation.Context.User).Should().Equal("Importer");
	}

	// A caller-supplied user
	// -------------------------------------------------------------

	[Fact]
	public void Begin_RejectsACallerSuppliedUser() {
		var (factory, accessor, _) = CreateFactory();
		var person = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "u-1")], "Cirreum.Entra"));

		var act = () => factory.Begin(new() { User = person, OriginScheme = "Cirreum.Entra" });

		act.Should().Throw<NotSupportedException>().WithMessage("*HostInvocationOptions.User*");
		accessor.Current.Should().BeNull();
	}

	// Registration
	// -------------------------------------------------------------

	[Fact]
	public void AddCoreServices_RegistersTheFactory_AndDeclaresTheHostScheme() {
		var services = new ServiceCollection();

		services.AddCoreServices();

		services.Should().Contain(d => d.ServiceType == typeof(IHostInvocationFactory));
		services.Should().Contain(d => d.ServiceType == typeof(IInvocationContextAccessor));
		services.Should().Contain(d => d.ServiceType == typeof(IUserStateAccessor));
		services
			.Select(d => d.ImplementationInstance)
			.OfType<SchemeClaimAuthorityRegistration>()
			.Should().ContainSingle(r => r.Scheme == HostInvocationDefaults.Scheme && r.SubjectKind == SubjectKind.Machine);
	}

}
