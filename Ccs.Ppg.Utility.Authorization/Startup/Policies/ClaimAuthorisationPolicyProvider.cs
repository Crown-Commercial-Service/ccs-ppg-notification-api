using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Ccs.Ppg.Utility.Authorization.Services;

namespace Ccs.Ppg.Utility.Authorization
{
  public class ClaimAuthorisationPolicyProvider : IAuthorizationPolicyProvider
  {
    public DefaultAuthorizationPolicyProvider FallbackPolicyProvider { get; }

    private readonly IHttpContextAccessor _httpContextAccessor;

    public ClaimAuthorisationPolicyProvider(IOptions<AuthorizationOptions> options, IHttpContextAccessor httpContextAccessor)
    {
      FallbackPolicyProvider = new DefaultAuthorizationPolicyProvider(options);
      _httpContextAccessor = httpContextAccessor;
    }

    public async Task<AuthorizationPolicy> GetPolicyAsync(string policyName)
    {
      if (!policyName.StartsWith(ClaimAuthoriseAttribute.POLICY_PREFIX))
      {
        return await FallbackPolicyProvider.GetPolicyAsync(policyName);
      }

      var policyBuilder = new AuthorizationPolicyBuilder();
      var claimList = GetRequiredClaims(policyName);

      // Evaluated inside RequireAssertion so ASP.NET Core policy caching never reuses a
      // service-caller assertion for a user request (or vice versa).
      policyBuilder.RequireAssertion(context =>
      {
        var services = _httpContextAccessor.HttpContext?.RequestServices;
        var requestContext = services?.GetService<RequestContext>();
        var authService = services?.GetService<IAuthService>();

        if (requestContext == null || authService == null)
        {
          return false;
        }

        if (requestContext.CallerType == CallerType.Service)
        {
          // Service callers are restricted to the scopes granted to the validated API key.
          return authService.AuthorizeServiceCaller(claimList);
        }

        return authService.AuthorizeUser(claimList);
      });

      return await Task.FromResult(policyBuilder.Build());
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync()
    {
      return ((IAuthorizationPolicyProvider)FallbackPolicyProvider).GetDefaultPolicyAsync();
    }

    public Task<AuthorizationPolicy> GetFallbackPolicyAsync()
    {
      return ((IAuthorizationPolicyProvider)FallbackPolicyProvider).GetFallbackPolicyAsync();
    }

    private static string[] GetRequiredClaims(string policyName)
    {
      var claimString = policyName.Substring(ClaimAuthoriseAttribute.POLICY_PREFIX.Length);
      return claimString.Split(',');
    }
  }
}