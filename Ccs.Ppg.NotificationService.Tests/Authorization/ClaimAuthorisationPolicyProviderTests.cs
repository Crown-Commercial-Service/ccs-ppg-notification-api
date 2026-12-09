using Ccs.Ppg.Utility.Authorization;
using Ccs.Ppg.Utility.Authorization.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Moq;
using System.Security.Claims;
using Xunit;

namespace Ccs.Ppg.NotificationService.Tests.Authorization
{
    public class ClaimAuthorisationPolicyProviderTests
    {
        private const string ConfiguredApiKey = "configured-api-key";
        private const string PolicyName = ClaimAuthoriseAttribute.POLICY_PREFIX + "ORG_ADMINISTRATOR";

        private static ClaimAuthorisationPolicyProvider CreateProvider(string apiKeyHeaderValue, Mock<IAuthService> mockAuthService)
        {
            var mockHeaders = new Mock<IHeaderDictionary>();
            mockHeaders.Setup(h => h["X-API-Key"]).Returns(new StringValues(apiKeyHeaderValue));

            var mockRequest = new Mock<HttpRequest>();
            mockRequest.Setup(r => r.Headers).Returns(mockHeaders.Object);

            var mockConfig = new Mock<IConfiguration>();
            mockConfig.Setup(c => c["ApiKey"]).Returns(ConfiguredApiKey);

            var mockServiceProvider = new Mock<IServiceProvider>();
            mockServiceProvider.Setup(s => s.GetService(typeof(IConfiguration))).Returns(mockConfig.Object);
            mockServiceProvider.Setup(s => s.GetService(typeof(IAuthService))).Returns(mockAuthService.Object);

            var mockHttpContext = new Mock<HttpContext>();
            mockHttpContext.Setup(c => c.Request).Returns(mockRequest.Object);
            mockHttpContext.Setup(c => c.RequestServices).Returns(mockServiceProvider.Object);

            var mockHttpContextAccessor = new Mock<IHttpContextAccessor>();
            mockHttpContextAccessor.Setup(a => a.HttpContext).Returns(mockHttpContext.Object);

            return new ClaimAuthorisationPolicyProvider(Options.Create(new AuthorizationOptions()), mockHttpContextAccessor.Object);
        }

        private static async Task<bool> IsPolicySatisfiedAsync(AuthorizationPolicy policy)
        {
            var authorizationHandlerContext = new AuthorizationHandlerContext(policy.Requirements, new ClaimsPrincipal(), null);

            foreach (var handler in policy.Requirements.OfType<IAuthorizationHandler>())
            {
                await handler.HandleAsync(authorizationHandlerContext);
            }

            return authorizationHandlerContext.HasSucceeded;
        }

        [Fact]
        public async Task DoesNotBypassAuthorisation_WhenApiKeyHeaderValueIsWrong()
        {
            var mockAuthService = new Mock<IAuthService>();
            mockAuthService.Setup(a => a.AuthorizeUser(It.IsAny<string[]>())).Returns(false);
            var provider = CreateProvider("not-the-configured-api-key", mockAuthService);

            var policy = await provider.GetPolicyAsync(PolicyName);

            Assert.False(await IsPolicySatisfiedAsync(policy));
            mockAuthService.Verify(a => a.AuthorizeUser(It.IsAny<string[]>()), Times.Once);
        }

        [Fact]
        public async Task BypassesAuthorisation_WhenApiKeyHeaderValueMatchesConfiguredKey()
        {
            var mockAuthService = new Mock<IAuthService>();
            var provider = CreateProvider(ConfiguredApiKey, mockAuthService);

            var policy = await provider.GetPolicyAsync(PolicyName);

            Assert.True(await IsPolicySatisfiedAsync(policy));
            mockAuthService.Verify(a => a.AuthorizeUser(It.IsAny<string[]>()), Times.Never);
        }
    }
}