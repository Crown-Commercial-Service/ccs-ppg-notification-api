using  Ccs.Ppg.Utility.Authorization.Repositories;
using Ccs.Ppg.Utility.Cache.Config;
using Ccs.Ppg.Utility.Cache.Services.IServices;
using Ccs.Ppg.Utility.Exceptions.Exceptions;
using Microsoft.Extensions.Configuration;

namespace  Ccs.Ppg.Utility.Authorization.Services
{
    public class AuthService : IAuthService
    {

        private readonly IRedisCacheService _redisCacheService;
        private readonly RequestContext _requestContext;
        private readonly RedisCacheConfig _redisCacheConfig;
        private readonly IOrganizationRepository _organizationRepository;

        public AuthService(RequestContext requestContext,
            IRedisCacheService redisCacheService,
            IConfiguration config,
            IOrganizationRepository organizationRepository)
        {
            _requestContext = requestContext;
            _redisCacheService = redisCacheService;
            _redisCacheConfig = config.GetSection("RedisCache").Get<RedisCacheConfig>();
            _organizationRepository = organizationRepository;
        }

        public async Task<bool> AuthorizeForOrganisationAsync(RequestType requestType)
        {
            var roles = _requestContext.Roles ?? new List<string>();
            var isCcsAdminRequest = roles.Contains("ORG_USER_SUPPORT") || roles.Contains("MANAGE_SUBSCRIPTIONS");
            var isAuthorizedForOrganisation = false;

            if (requestType == RequestType.HavingOrgId)
            {
                isAuthorizedForOrganisation = IsSameOrganisation(_requestContext.CiiOrganisationId, _requestContext.RequestIntendedOrganisationId);
            }
            else if (requestType == RequestType.NotHavingOrgId)
            {
                var cacheKey = $"{CacheKeyConstant.UserOrganisation}-{_requestContext.RequestIntendedUserName}";
                var intendedOrganisationId = await _redisCacheService.Get<string>(cacheKey);

                if (string.IsNullOrEmpty(intendedOrganisationId))
                {
                    intendedOrganisationId = _organizationRepository.GetOrganizationId(_requestContext.RequestIntendedUserName);

                    // Never cache an unresolved organisation, it would be treated as a cache hit later on
                    if (!string.IsNullOrEmpty(intendedOrganisationId))
                    {
                        await _redisCacheService.Set(cacheKey, intendedOrganisationId,
                            new TimeSpan(0, _redisCacheConfig.ExpirationTimeInMinutes, 0));
                    }
                }

                isAuthorizedForOrganisation = IsSameOrganisation(_requestContext.CiiOrganisationId, intendedOrganisationId);
            }

            if (!isAuthorizedForOrganisation && !isCcsAdminRequest)
            {
                throw new ForbiddenException();
            }

            return true;
        }

        public bool AuthorizeUser(string[] claimList)
        {
            var roles = _requestContext.Roles ?? new List<string>();
            var isAuthorized = roles.Any(r => claimList.Any(c => r == c));

            // Org users (having only the ORG_DEFAULT_USER role) should not access other user details.
            // This is an extra restriction on top of the role claim check, so it may only narrow an
            // already successful result. It must never turn a failed role check into an authorised one.
            if (isAuthorized && _requestContext.RequestType == RequestType.NotHavingOrgId && roles.Count == 1 && roles.Contains("ORG_DEFAULT_USER"))
            {
                isAuthorized = !string.IsNullOrWhiteSpace(_requestContext.UserName)
                               && _requestContext.UserName == _requestContext.RequestIntendedUserName;
            }

            if (!isAuthorized)
            {
                throw new ForbiddenException();
            }

            return isAuthorized;
        }
        
        /// <summary>
        /// Both organisations must be known before they can be considered a match. Treating a missing
        /// organisation id as a match would authorise the caller for every tenant.
        /// </summary>
        private static bool IsSameOrganisation(string callerOrganisationId, string intendedOrganisationId)
        {
            return !string.IsNullOrWhiteSpace(callerOrganisationId)
                   && !string.IsNullOrWhiteSpace(intendedOrganisationId)
                   && callerOrganisationId == intendedOrganisationId;
        }
        
        /// <summary>
        /// Authorizes a service to service caller (authenticated with the service api key). Such a caller has no
        /// user or organisation context, so it is only allowed through when the access the endpoint requires has
        /// been granted explicitly as a scope of the api key.
        /// </summary>
        public bool AuthorizeServiceCaller(string[] requiredScopes)
        {
            var grantedScopes = _requestContext.ServiceScopes ?? new List<string>();

            var isAuthorized = grantedScopes.Any(granted => requiredScopes.Any(required => string.Equals(granted, required, StringComparison.OrdinalIgnoreCase)));

            if (!isAuthorized)
            {
                throw new ForbiddenException();
            }

            return isAuthorized;
        }
    }
}
