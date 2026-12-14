# Cirreum.Services.Console

[![NuGet Version](https://img.shields.io/nuget/v/Cirreum.Services.Console.svg?style=flat-square&labelColor=1F1F1F&color=003D8F)](https://www.nuget.org/packages/Cirreum.Services.Console/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/Cirreum.Services.Console.svg?style=flat-square&labelColor=1F1F1F&color=003D8F)](https://www.nuget.org/packages/Cirreum.Services.Console/)
[![GitHub Release](https://img.shields.io/github/v/release/cirreum/Cirreum.Services.Console?style=flat-square&labelColor=1F1F1F&color=FF3B2E)](https://github.com/cirreum/Cirreum.Services.Console/releases)
[![License](https://img.shields.io/badge/license-MIT-F2F2F2?style=flat-square&labelColor=1F1F1F)](https://github.com/cirreum/Cirreum.Services.Console/blob/main/LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0-003D8F?style=flat-square&labelColor=1F1F1F)](https://dotnet.microsoft.com/)

**Infrastructure services for headless .NET applications**

## Overview

**Cirreum.Services.Console** provides the services a headless Cirreum application runs on: a job host, a daemon, a migration or maintenance tool. Such a program has no HTTP surface and no inbound caller; the work it starts runs as the host itself.

## Features

- **Host invocation**: `IHostInvocationFactory` for a program with no inbound callers. Each invocation runs as the host, a machine subject named for the application, on the `Cirreum.Host` scheme, with its own service scope, a cancellation token linked to shutdown, and the roles it is given
- **User state**: `IUserState` for the current invocation, so authorization, validation and audit stamping see the host as the caller
- **Clock**: timezone-aware `IDateTimeClock` over `TimeProvider`
- **File system**: local `IFileSystem` with retry, plus CSV reading and writing

There is no ASP.NET Core dependency.

## Usage

Applications normally take this package through `Cirreum.Runtime.Console`, which registers it. To register it directly:

```csharp
services.AddCoreServices();
```

Work runs inside a host invocation:

```csharp
await using var invocation = hostInvocations.Begin(new HostInvocationOptions {
    Roles = ["app:system"]
});

var dispatcher = invocation.Context.Services.GetRequiredService<IDispatcher>();
await dispatcher.DispatchAsync(new RebuildIndex(), invocation.Context.Aborted);
```

Roles given on the call replace the defaults bound from `Cirreum:Invocation:Host:DefaultRoles`.

### A caller-supplied user is not supported

`HostInvocationOptions.User` continues work on behalf of a person. A console application authenticates no one, so `Begin` throws `NotSupportedException` when it is set. Every invocation runs as the host.

## Documentation


## Contribution Guidelines

1. **Be conservative with new abstractions**  
   The API surface must remain stable and meaningful.

2. **Limit dependency expansion**  
   Only add foundational, version-stable dependencies.

3. **Favor additive, non-breaking changes**  
   Breaking changes ripple through the entire ecosystem.

4. **Include thorough unit tests**  
   All primitives and patterns should be independently testable.

5. **Document architectural decisions**  
   Context and reasoning should be clear for future maintainers.

6. **Follow .NET conventions**  
   Use established patterns from Microsoft.Extensions.* libraries.

## Versioning

Cirreum.Services.Console follows [Semantic Versioning](https://semver.org/):

- **Major** - Breaking API changes
- **Minor** - New features, backward compatible
- **Patch** - Bug fixes, backward compatible

## License

This project is licensed under the MIT License - see the [LICENSE](LICENSE) file for details.

---

**Cirreum Foundation Framework**  
*Layered simplicity for modern .NET*