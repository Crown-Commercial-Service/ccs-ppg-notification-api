using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Ccs.Ppg.Utility.Authorization.Services;

namespace Ccs.Ppg.Utility.Authorization
{
    public class OrganisationAuthorisationPolicyProvider : IAuthorizationPolicyProvider
    {
        public DefaultAuthorizationPolicyProvider FallbackPolicyProvider { get; }

        private readonly IHttpContextAccessor _httpContextAccessor;

        public OrganisationAuthorisationPolicyProvider(IOptions<AuthorizationOptions> options, IHttpContextAccessor httpContextAccessor)
        {
            FallbackPolicyProvider = new DefaultAuthorizationPolicyProvider(options);
            _httpContextAccessor = httpContextAccessor;
        }

        public async Task<AuthorizationPolicy> GetPolicyAsync(string policyName)
        {
            if (!policyName.StartsWith(OrganisationAuthoriseAttribute.POLICY_PREFIX))
            {
                return await FallbackPolicyProvider.GetPolicyAsync(policyName);
            }

            var requestType = policyName.Substring(OrganisationAuthoriseAttribute.POLICY_PREFIX.Length);
            var policyBuilder = new AuthorizationPolicyBuilder();

            // Evaluated inside RequireAssertion so ASP.NET Core policy caching never reuses a
            // service-caller assertion for a user request (or vice versa).
            policyBuilder.RequireAssertion(async context =>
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
                    // Service callers have no organisation context, so cross-organisation access has to be
                    // granted explicitly as a scope of the validated API key.
                    return authService.AuthorizeServiceCaller(new[] { requestType });
                }

                if (requestType == "ORGANISATION" || requestType == "USER_POST")
                {
                    return await authService.AuthorizeForOrganisationAsync(RequestType.HavingOrgId);
                }
                else if (requestType == "USER")
                {
                    return await authService.AuthorizeForOrganisationAsync(RequestType.NotHavingOrgId);
                }

                return false;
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
    }
}