using Ccs.Ppg.Utility.Authorization.Services;
using Ccs.Ppg.Utility.Cache.Services;
using Ccs.Ppg.Utility.Cache.Services.IServices;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System.IdentityModel.Tokens.Jwt;
using System.Net;

namespace Ccs.Ppg.Utility.Authorization
{
    public class SessionAuthorizationMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly IRedisCacheService _redisCacheService;
        private readonly IConfiguration _config;
        private readonly ITokenService _tokenService;
        private readonly ICcsServiceCacheService _ccsServiceCacheService;
        private const string healthEndPoint = "health-check";

        public SessionAuthorizationMiddleware(RequestDelegate next,
            IRedisCacheService redisCacheService,
            IConfiguration config,
            ITokenService tokenService,
            ICcsServiceCacheService ccsServiceCacheService)
        {
            _next = next;
            _redisCacheService = redisCacheService;
            _config = config;
            _tokenService = tokenService;
            _ccsServiceCacheService = ccsServiceCacheService;
        }

        public async Task Invoke(HttpContext context, RequestContext requestContext)
        {
            var path = context.Request.Path.Value?.Trim('/') ?? string.Empty;

            // The request may be valid or not, so check that
            if (string.Equals(path, healthEndPoint, StringComparison.OrdinalIgnoreCase))
            {
                // The request is for a health endpoint, so just let it through
                context.Response.StatusCode = 200;
                return;
            }

            // A valid bearer token or API Key is sufficient to validate the request, so check for those
            var success = await ValidateTokenOrApiKey(context, requestContext);

            // Provided the validation succeeded, we're good, so proceed
            if (success)
                await _next(context);
        }

        private async Task<bool> ValidateTokenOrApiKey(HttpContext context, RequestContext requestContext)
        {
            requestContext.IpAddress = context.GetRemoteIPAddress();
            requestContext.Device = context.Request.Headers["User-Agent"].FirstOrDefault();
            var apiKey = context.Request.Headers["X-API-Key"].FirstOrDefault();
            var bearerToken = context.Request.Headers["Authorization"].FirstOrDefault();

            var apiKeyPresented = !string.IsNullOrWhiteSpace(apiKey);
            var bearerTokenPresented = !string.IsNullOrWhiteSpace(bearerToken);

            // Every credential that is presented has to be positively verified. The presence of a
            // header is never treated as proof of authentication.
            if (apiKeyPresented && !ApiKeyValidator.IsValidApiKey(apiKey, _config["ApiKey"]))
            {
                // An API key was supplied but failed validation, so block the request
                context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
                return false;
            }

            // At least one credential has to be presented
            if (!apiKeyPresented && !bearerTokenPresented)
            {
                // Neither an API key nor a bearer token was passed, so block the request
                context.Response.StatusCode = (int)HttpStatusCode.Unauthorized;
                return false;
            }

            if (bearerTokenPresented)
            {
                // The token identifies the caller, even when a valid API key is sent alongside it.
                requestContext.CallerType = CallerType.User;
                await ValidateToken(bearerToken!, requestContext);
            }
            else
            {
                requestContext.CallerType = CallerType.Service;
                requestContext.ServiceScopes = GetConfiguredServiceScopes();
            }

            // If we've gotten this far, all presented credentials passed validation, so return a positive indicator
            return true;
        }

        /// <summary>
        /// Scopes granted to API key (service-to-service) callers, configured as a comma-separated list.
        /// When nothing is configured, the API key grants no access to annotated endpoints.
        /// </summary>
        private List<string> GetConfiguredServiceScopes()
        {
            return (_config["ApiKeyScopes"] ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList();
        }

        private async Task<bool> ValidateToken(string bearerToken, RequestContext requestContext)
        {
            if (!bearerToken.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                // The bearer token passed in appears to be invalid, so block the request
                throw new UnauthorizedAccessException();
            }

            var token = bearerToken["Bearer ".Length..].Trim();
            var result = await _tokenService.ValidateTokenAsync(token, _config,
              new List<string>() { "uid", "ciiOrgId", "sub", JwtRegisteredClaimNames.Jti, JwtRegisteredClaimNames.Exp, "roles", "caller", "sid" });

            if (result.IsValid && result.ClaimValues != null)
            {
                // Token appears to be valid, so validate the session and populate necessary data
                await ValidateSession(result);
                await PopulateRequestContext(requestContext, result);
            }
            else
            {
                // Token has failed validation, so block the request
                throw new UnauthorizedAccessException();
            }
            
            // If we've gotten this far it's passed our checks, so return a positive indicator
            return true;
        }

        private async Task PopulateRequestContext(RequestContext requestContext, JwtTokenValidationInfo result)
        {
            var claims = result.ClaimValues!;
            if (!claims.TryGetValue("sub", out var sub) || string.IsNullOrWhiteSpace(sub) ||
                !claims.TryGetValue("uid", out var uidRaw) || !int.TryParse(uidRaw, out var uid))
            {
                // Required data looks to be missing, so block the request
                throw new UnauthorizedAccessException();
            }

            claims.TryGetValue("caller", out var caller);
            if (string.Equals(caller, "service", StringComparison.OrdinalIgnoreCase))
            {
                requestContext.CallerType = CallerType.Service;
                requestContext.ServiceClientId = sub;
                requestContext.ServiceId = uid;
                requestContext.ServiceScopes = GetConfiguredServiceScopes();
            }
            else
            {
                requestContext.CallerType = CallerType.User;
                requestContext.UserId = uid;
                requestContext.UserName = sub;

                var serviceId = await _ccsServiceCacheService.GetDashBoardServiceId();
                if (serviceId != null)
                    requestContext.ServiceId = (int)serviceId;
            }

            requestContext.CiiOrganisationId = claims.TryGetValue("ciiOrgId", out var orgId) ? orgId : null;
            requestContext.Roles = claims.TryGetValue("roles", out var rolesRaw) && !string.IsNullOrWhiteSpace(rolesRaw)
                ? rolesRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
                : new List<string>();
        }

        private async Task ValidateSession(JwtTokenValidationInfo result)
        {
            var claims = result.ClaimValues!;
            if (!claims.TryGetValue("sub", out var sub) || string.IsNullOrWhiteSpace(sub) ||
                !claims.TryGetValue(JwtRegisteredClaimNames.Jti, out var jti) || string.IsNullOrWhiteSpace(jti) ||
                !claims.TryGetValue("sid", out var sessionId) || string.IsNullOrWhiteSpace(sessionId))
            {
                // Required data looks to be missing, so block the request
                throw new UnauthorizedAccessException();
            }

            var isInvalidSession = await _redisCacheService.Get<bool>(sessionId);
            if (isInvalidSession)
            {
                // Session was invalidated due to logout from other clients, so block the request
                throw new UnauthorizedAccessException();
            }

            var forceSignout = await _redisCacheService.Get<bool>(CacheKeyConstant.ForceSignoutKey + sub);
            if (forceSignout) //check if user is entitled to force signout
            {
                throw new UnauthorizedAccessException();
            }
            else
            {
                var value = await _redisCacheService.Get<string>(CacheKeyConstant.BlockedListKey + jti);
                if (!string.IsNullOrEmpty(value))
                {
                    //Should terminate surving
                    throw new UnauthorizedAccessException();
                }
            }
        }
    }
}