using Ccs.Ppg.Utility.Authorization;
using Ccs.Ppg.Utility.Authorization.Repositories;
using Ccs.Ppg.Utility.Authorization.Services;
using Ccs.Ppg.Utility.Cache.Services.IServices;
using Ccs.Ppg.Utility.Exceptions.Exceptions;
using Microsoft.Extensions.Configuration;
using Moq;
using Xunit;

namespace Ccs.Ppg.NotificationService.Tests.Services
{
    public class AuthServiceTests
    {
        private static AuthService GetAuthService(RequestContext requestContext)
        {
            var mockConfigurationSection = new Mock<IConfigurationSection>();
            mockConfigurationSection.Setup(s => s.GetChildren()).Returns(new List<IConfigurationSection>());

            var mockConfiguration = new Mock<IConfiguration>();
            mockConfiguration.Setup(c => c.GetSection("RedisCache")).Returns(mockConfigurationSection.Object);

            return new AuthService(requestContext, Mock.Of<IRedisCacheService>(), mockConfiguration.Object,
              Mock.Of<IOrganizationRepository>());
        }

        public class AuthorizeUser
        {
            public static IEnumerable<object[]> ClaimsNotHeldByOrgDefaultUser => new List<object[]>
            {
                // Claim guarding the admin role granting endpoints
                new object[] { "ORG_USER_SUPPORT" },
                new object[] { "ORG_ADMINISTRATOR" }
            };

            [Theory]
            [MemberData(nameof(ClaimsNotHeldByOrgDefaultUser))]
            public void ThrowsForbiddenException_WhenOrgDefaultUserTargetsThemselvesWithoutRequiredClaim(string claim)
            {
                // The self identity rule is a restriction, not a substitute for the role claim check.
                // An ORG_DEFAULT_USER must never obtain a claim it does not hold just because the
                // request targets themselves.
                var requestContext = new RequestContext
                {
                    UserName = "defaultuser@yopmail.com",
                    RequestIntendedUserName = "defaultuser@yopmail.com",
                    RequestType = RequestType.NotHavingOrgId,
                    Roles = new List<string> { "ORG_DEFAULT_USER" }
                };

                var authService = GetAuthService(requestContext);

                Assert.Throws<ForbiddenException>(() => authService.AuthorizeUser(new string[] { claim }));
            }

            [Fact]
            public void ReturnsTrue_WhenOrgDefaultUserHoldsRequiredClaimAndTargetsThemselves()
            {
                var requestContext = new RequestContext
                {
                    UserName = "defaultuser@yopmail.com",
                    RequestIntendedUserName = "defaultuser@yopmail.com",
                    RequestType = RequestType.NotHavingOrgId,
                    Roles = new List<string> { "ORG_DEFAULT_USER" }
                };

                var authService = GetAuthService(requestContext);

                Assert.True(authService.AuthorizeUser(new string[] { "ORG_DEFAULT_USER" }));
            }
        }
    }
}