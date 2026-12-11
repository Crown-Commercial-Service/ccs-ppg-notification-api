using Ccs.Ppg.Utility.Authorization;
using Ccs.Ppg.Utility.Authorization.Repositories;
using Ccs.Ppg.Utility.Authorization.Services;
using Ccs.Ppg.Utility.Cache.Services.IServices;
using Ccs.Ppg.Utility.Exceptions.Exceptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Moq;
using System.Security.Claims;
using Xunit;

namespace Ccs.Ppg.NotificationService.Tests.Services
{
    public class AuthorizationTests
    {
        [Fact]
        public async Task ApiKeyHeaderWithoutServiceClientScope_DoesNotBypassClaimAuthorisation()
        {
            var requestContext = new RequestContext
            {
                Roles = new List<string> { "ORG_DEFAULT_USER" }
            };
            var authService = new Mock<IAuthService>();
            authService.Setup(s => s.AuthorizeUser(It.IsAny<string[]>())).Returns(false);

            var policyProvider = new ClaimAuthorisationPolicyProvider(
              Options.Create(new AuthorizationOptions()),
              CreateHttpContextAccessor(requestContext, authService.Object, "not-the-configured-api-key"));

            var policy = await policyProvider.GetPolicyAsync($"{ClaimAuthoriseAttribute.POLICY_PREFIX}ORG_ADMINISTRATOR");

            Assert.False(await EvaluatePolicyAsync(policy));
            authService.Verify(s => s.AuthorizeUser(It.IsAny<string[]>()), Times.Once);
        }

        [Fact]
        public async Task UnknownOrganisationIds_AreNotTreatedAsTheSameOrganisation()
        {
            var requestContext = new RequestContext
            {
                Roles = new List<string> { "ORG_ADMINISTRATOR" },
                CiiOrganisationId = null,
                RequestIntendedOrganisationId = null
            };
            var authService = new AuthService(requestContext,
              new Mock<IRedisCacheService>().Object,
              CreateConfiguration(),
              new Mock<IOrganizationRepository>().Object);

            await Assert.ThrowsAsync<ForbiddenException>(() => authService.AuthorizeForOrganisationAsync(RequestType.HavingOrgId));
        }

        private static IConfiguration CreateConfiguration()
        {
            return new ConfigurationBuilder()
              .AddInMemoryCollection(new Dictionary<string, string?>
              {
                  { "RedisCache:IsEnabled", "true" },
                  { "RedisCache:ExpirationTimeInMinutes", "10" }
              })
              .Build();
        }

        private static IHttpContextAccessor CreateHttpContextAccessor(RequestContext requestContext, IAuthService authService, string apiKey)
        {
            var serviceProvider = new Mock<IServiceProvider>();
            serviceProvider.Setup(s => s.GetService(typeof(RequestContext))).Returns(requestContext);
            serviceProvider.Setup(s => s.GetService(typeof(IAuthService))).Returns(authService);

            var headers = new Mock<IHeaderDictionary>();
            headers.Setup(h => h[It.IsAny<string>()]).Returns(new StringValues(apiKey));

            var request = new Mock<HttpRequest>();
            request.Setup(r => r.Headers).Returns(headers.Object);

            var httpContext = new Mock<HttpContext>();
            httpContext.Setup(c => c.Request).Returns(request.Object);
            httpContext.Setup(c => c.RequestServices).Returns(serviceProvider.Object);

            var httpContextAccessor = new Mock<IHttpContextAccessor>();
            httpContextAccessor.Setup(a => a.HttpContext).Returns(httpContext.Object);
            return httpContextAccessor.Object;
        }

        private static async Task<bool> EvaluatePolicyAsync(AuthorizationPolicy policy)
        {
            var handlerContext = new AuthorizationHandlerContext(policy.Requirements,
              new ClaimsPrincipal(new ClaimsIdentity()), null);

            foreach (var handler in policy.Requirements.OfType<IAuthorizationHandler>())
            {
                await handler.HandleAsync(handlerContext);
            }

            return handlerContext.HasSucceeded;
        }
    }
}