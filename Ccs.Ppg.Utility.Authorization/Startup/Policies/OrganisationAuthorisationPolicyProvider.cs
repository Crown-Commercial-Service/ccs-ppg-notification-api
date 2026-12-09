using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using  Ccs.Ppg.Utility.Authorization.Services;

namespace  Ccs.Ppg.Utility.Authorization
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
            var xapiKey = _httpContextAccessor.HttpContext.Request.Headers["X-API-Key"].FirstOrDefault();

            if (policyName.StartsWith(OrganisationAuthoriseAttribute.POLICY_PREFIX))
            {
                var requestType = policyName.Substring(OrganisationAuthoriseAttribute.POLICY_PREFIX.Length);
                var policyBuilder = new AuthorizationPolicyBuilder();

                var config = _httpContextAccessor.HttpContext?.RequestServices.GetService<IConfiguration>();
                var configuredApiKey = config?["ApiKey"];

                if (!string.IsNullOrWhiteSpace(configuredApiKey) && ApiKeyValidator.IsValidApiKey(xapiKey, configuredApiKey)) //  Requests with a verified api key are trusted service to service calls
                {
                    policyBuilder.RequireAssertion(context => true);
                }
                else
                {
                    var authService = _httpContextAccessor.HttpContext.RequestServices.GetService<IAuthService>();

                    policyBuilder.RequireAssertion(async context =>
                    {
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
                }

                return await Task.FromResult(policyBuilder.Build());
            }

            return await FallbackPolicyProvider.GetPolicyAsync(policyName);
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