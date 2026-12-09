using Ccs.Ppg.Utility.Authorization;
using Ccs.Ppg.Utility.Authorization.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Moq;
using System.Security.Claims;
using Xunit;

namespace Ccs.Ppg.NotificationService.Tests.Authorization
{
    public class ClaimAuthorisationPolicyProviderTests
    {
        private const string PolicyName = ClaimAuthoriseAttribute.POLICY_PREFIX + "ORG_ADMINISTRATOR";

        private static ClaimAuthorisationPolicyProvider CreateProvider(
            RequestContext requestContext,
            Mock<IAuthService> mockAuthService,
            string? apiKeyHeaderValue = null)
        {
            var mockHeaders = new Mock<IHeaderDictionary>();
            if (apiKeyHeaderValue != null)
            {
                mockHeaders.Setup(h => h["X-API-Key"]).Returns(new StringValues(apiKeyHeaderValue));
            }

            var mockRequest = new Mock<HttpRequest>();
            mockRequest.Setup(r => r.Headers).Returns(mockHeaders.Object);

            var mockServiceProvider = new Mock<IServiceProvider>();
            mockServiceProvider.Setup(s => s.GetService(typeof(RequestContext))).Returns(requestContext);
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
        public async Task DoesNotBypassAuthorisation_WhenCallerIsNotService()
        {
            var mockAuthService = new Mock<IAuthService>();
            mockAuthService.Setup(a => a.AuthorizeUser(It.IsAny<string[]>())).Returns(false);
            var requestContext = new RequestContext { CallerType = CallerType.User };
            var provider = CreateProvider(requestContext, mockAuthService, "not-the-configured-api-key");

            var policy = await provider.GetPolicyAsync(PolicyName);

            Assert.False(await IsPolicySatisfiedAsync(policy));
            mockAuthService.Verify(a => a.AuthorizeUser(It.IsAny<string[]>()), Times.Once);
            mockAuthService.Verify(a => a.AuthorizeServiceCaller(It.IsAny<string[]>()), Times.Never);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task AuthorisesViaServiceCallerScope_WhenCallerIsService(bool isScopeGranted)
        {
            var mockAuthService = new Mock<IAuthService>();
            mockAuthService.Setup(a => a.AuthorizeServiceCaller(It.IsAny<string[]>())).Returns(isScopeGranted);
            var requestContext = new RequestContext { CallerType = CallerType.Service };
            var provider = CreateProvider(requestContext, mockAuthService);

            var policy = await provider.GetPolicyAsync(PolicyName);

            Assert.Equal(isScopeGranted, await IsPolicySatisfiedAsync(policy));
            mockAuthService.Verify(a => a.AuthorizeServiceCaller(It.Is<string[]>(claims => claims.Contains("ORG_ADMINISTRATOR"))), Times.Once);
            mockAuthService.Verify(a => a.AuthorizeUser(It.IsAny<string[]>()), Times.Never);
        }

        [Fact]
        public async Task GetPolicyAsync_StillAppliesClaimCheck_WhenApiKeyHeaderIsPresent()
        {
            var authService = new Mock<IAuthService>();
            authService.Setup(s => s.AuthorizeUser(It.IsAny<string[]>())).Returns(false);

            // A caller authenticated as a user, who additionally sends an X-API-Key header.
            var requestContext = new RequestContext
            {
                CallerType = CallerType.User,
                Roles = new List<string> { "ORG_DEFAULT_USER" }
            };

            var services = new ServiceCollection();
            services.AddSingleton(requestContext);
            services.AddSingleton(authService.Object);

            var httpContext = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
            httpContext.Request.Headers["X-API-Key"] = "any-value";

            var policyProvider = new ClaimAuthorisationPolicyProvider(Options.Create(new AuthorizationOptions()),
                new HttpContextAccessor { HttpContext = httpContext });

            var policy = await policyProvider.GetPolicyAsync($"{ClaimAuthoriseAttribute.POLICY_PREFIX}ORG_USER_SUPPORT");

            var requirement = Assert.IsType<AssertionRequirement>(Assert.Single(policy!.Requirements));
            var handlerContext = new AuthorizationHandlerContext(policy.Requirements, new ClaimsPrincipal(new ClaimsIdentity()), null);
            await requirement.HandleAsync(handlerContext);

            Assert.False(handlerContext.HasSucceeded);
            authService.Verify(s => s.AuthorizeUser(It.Is<string[]>(claims => claims.Contains("ORG_USER_SUPPORT"))), Times.Once);
        }
    }
}