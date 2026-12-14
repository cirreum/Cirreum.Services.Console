namespace Cirreum.Security;

using System.Security.Claims;

/// <summary>
/// The user state of a console application: the host itself while an invocation is
/// current, and anonymous otherwise.
/// </summary>
internal sealed class ConsoleUserState : UserStateBase {

	public override bool IsAuthenticationComplete { get; } = true;

	internal void SetAuthenticatedPrincipal(ClaimsPrincipal principal, SubjectKind subjectKind, bool isDevelopment) {

		ArgumentNullException.ThrowIfNull(principal);

		if (principal.Identity is not ClaimsIdentity { IsAuthenticated: true } claimsIdentity) {
			throw new InvalidOperationException(
				$"{nameof(principal)} must carry an authenticated {nameof(ClaimsIdentity)}.");
		}

		this._principal = principal;
		this._identity = claimsIdentity;
		this._isAuthenticated = true;
		this.SubjectKind = subjectKind;

		this._profile = new UserProfile(this._principal, TimeZoneInfo.Local.Id);
		ClaimsUserProfileEnricher.EnrichProfile(this._profile, claimsIdentity, captureUnknownClaims: isDevelopment);
		this.EnrichmentComplete();

		// The host has no application-user record.
		this.SetApplicationUser(null);

		if (!this.SessionStartTime.HasValue) {
			this.StartSession();
		}

	}

	internal void SetResolvedAuthenticationBoundary(AuthenticationBoundary boundary) {
		this.SetAuthenticationBoundary(boundary);
	}

}
