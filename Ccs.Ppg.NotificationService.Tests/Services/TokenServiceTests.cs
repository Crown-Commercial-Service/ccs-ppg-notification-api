using Ccs.Ppg.Utility.Authorization.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Moq;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace Ccs.Ppg.NotificationService.Tests.Services
{
    public class TokenServiceTests
    {
        private const string Issuer = "https://identity.test.local/";
        private const string Audience = "expected-audience";
        private const string SigningKeyId = "test-key";

        private static readonly List<string> RequestedClaims = new List<string>() { "uid", "ciiOrgId", "sub", "jti", "roles" };

        private readonly RSA _signingKey = RSA.Create(2048);

        [Fact]
        public async Task ValidateTokenWithoutAudienceAsync_ReturnsInvalid_WhenTokenIsNotSigned()
        {
            var tokenService = CreateTokenService();
            var forgedToken = CreateToken(null, DateTime.UtcNow.AddMinutes(10));

            var result = await tokenService.ValidateTokenWithoutAudienceAsync(forgedToken, CreateConfig(), RequestedClaims);

            Assert.False(result.IsValid);
        }

        [Fact]
        public async Task ValidateTokenWithoutAudienceAsync_ReturnsInvalid_WhenTokenHasExpired()
        {
            var tokenService = CreateTokenService();
            var expiredToken = CreateToken(CreateSigningCredentials(), DateTime.UtcNow.AddMinutes(-10));

            var result = await tokenService.ValidateTokenWithoutAudienceAsync(expiredToken, CreateConfig(), RequestedClaims);

            Assert.False(result.IsValid);
        }

        [Fact]
        public async Task ValidateTokenWithoutAudienceAsync_ReturnsValid_WhenTokenIsSignedAndAudienceDoesNotMatch()
        {
            var tokenService = CreateTokenService();
            var token = CreateToken(CreateSigningCredentials(), DateTime.UtcNow.AddMinutes(10));

            var result = await tokenService.ValidateTokenWithoutAudienceAsync(token, CreateConfig(), RequestedClaims);

            Assert.True(result.IsValid);
            Assert.Equal("test-org", result.ClaimValues["ciiOrgId"]);
        }

        private TokenService CreateTokenService()
        {
            var httpClient = new HttpClient(new StubHttpMessageHandler(CreateJwks()));
            var httpClientFactory = new Mock<IHttpClientFactory>();
            httpClientFactory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(httpClient);

            return new TokenService(httpClientFactory.Object);
        }

        private static IConfiguration CreateConfig()
        {
            var config = new Mock<IConfiguration>();
            config.Setup(c => c["JwtTokenSettings:Issuer"]).Returns(Issuer);
            config.Setup(c => c["JwtTokenSettings:audience"]).Returns(Audience);

            return config.Object;
        }

        private SigningCredentials CreateSigningCredentials()
        {
            return new SigningCredentials(new RsaSecurityKey(_signingKey) { KeyId = SigningKeyId }, SecurityAlgorithms.RsaSha256);
        }

        private string CreateJwks()
        {
            var parameters = _signingKey.ExportParameters(false);
            var modulus = Base64UrlEncoder.Encode(parameters.Modulus!);
            var exponent = Base64UrlEncoder.Encode(parameters.Exponent!);

            return "{\"keys\":[{\"kty\":\"RSA\",\"use\":\"sig\",\"alg\":\"RS256\",\"kid\":\"" + SigningKeyId +
              "\",\"n\":\"" + modulus + "\",\"e\":\"" + exponent + "\"}]}";
        }

        private static string CreateToken(SigningCredentials? signingCredentials, DateTime expires)
        {
            var descriptor = new SecurityTokenDescriptor
            {
                Issuer = Issuer,
                Audience = "some-other-audience",
                NotBefore = DateTime.UtcNow.AddMinutes(-20),
                IssuedAt = DateTime.UtcNow.AddMinutes(-20),
                Expires = expires,
                SigningCredentials = signingCredentials,
                Claims = new Dictionary<string, object>
                {
                    { "uid", "1" },
                    { "ciiOrgId", "test-org" },
                    { "sub", "attacker@yopmail.com" },
                    { "jti", Guid.NewGuid().ToString() },
                    { "roles", "ORG_ADMINISTRATOR" }
                }
            };

            return new JwtSecurityTokenHandler().CreateEncodedJwt(descriptor);
        }

        private sealed class StubHttpMessageHandler : HttpMessageHandler
        {
            private readonly string _response;

            public StubHttpMessageHandler(string response)
            {
                _response = response;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(_response, Encoding.UTF8, "application/json")
                });
            }
        }
    }
}