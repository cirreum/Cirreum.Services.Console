# Changelog

All notable changes to **Cirreum.Services.Console** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

For detailed migration steps on major version bumps, see the per-version migration
guides linked at the bottom of each entry.

---

## [Unreleased]

## [1.0.0] - 2026-12-14

### Added

- Initial release: the services a headless Cirreum application runs on.
  - `AddCoreServices()` registers host invocation, user state, the clock and the local file
    system.
  - `IHostInvocationFactory` for a console application. Every invocation runs as the host: a
    machine subject named for the application, on the `Cirreum.Host` scheme, in its own service
    scope, with a cancellation token linked to application shutdown. Default roles bind from
    `Cirreum:Invocation:Host` (`HostInvocationFactoryOptions`).
  - `HostInvocationOptions.User` is not supported and throws `NotSupportedException`: a console
    application authenticates no caller.
  - `IUserStateAccessor` resolving the host as a machine subject within an invocation and an
    anonymous user outside one.
  - `IDateTimeClock`, `IFileSystem` (local, with retry), `ICsvFileBuilder` and `ICsvFileReader`,
    with `ConsoleFileSystemExtensions`.
