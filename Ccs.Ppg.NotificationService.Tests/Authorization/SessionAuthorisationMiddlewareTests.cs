using System.Net;
using Ccs.Ppg.Utility.Authorization;
using Ccs.Ppg.Utility.Authorization.Services;
using Ccs.Ppg.Utility.Cache.Services;
using Ccs.Ppg.Utility.Cache.Services.IServices;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Moq;
using Xunit;

namespace Ccs.Ppg.NotificationService.Tests.Authorization
{
    public class SessionAuthorizationMiddlewareTests
    {
        [Fact]
        public async Task Invoke_ReturnsUnauthorized_WhenApiKeyIsInvalidAndBearerTokenIsPresent()
        {
            var nextCalled = false;
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { { "ApiKey", "valid-key" } })
                .Build();

            var tokenService = new Mock<ITokenService>();
            tokenService.Setup(s => s.ValidateTokenAsync(It.IsAny<string>(), It.IsAny<IConfiguration>(), It.IsAny<List<string>>()))
                .ReturnsAsync(new JwtTokenValidationInfo { IsValid = true, ClaimValues = new Dictionary<string, string>() });

            var middleware = new SessionAuthorizationMiddleware(_ => { nextCalled = true; return Task.CompletedTask; },
                new Mock<IRedisCacheService>().Object, config, tokenService.Object, new Mock<ICcsServiceCacheService>().Object);

            var httpContext = new DefaultHttpContext();
            httpContext.Request.Path = "/notification-service/email";
            httpContext.Request.Headers["X-API-Key"] = "not-the-configured-key";
            httpContext.Request.Headers["Authorization"] = "Bearer some-token";

            var requestContext = new RequestContext();

            await middleware.Invoke(httpContext, requestContext);

            Assert.Equal((int)HttpStatusCode.Unauthorized, httpContext.Response.StatusCode);
            Assert.False(nextCalled);
            Assert.Equal(CallerType.User, requestContext.CallerType);
            Assert.Empty(requestContext.ServiceScopes);
        }
    }
}