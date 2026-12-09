using System.Security.Cryptography;
using System.Text;

namespace Ccs.Ppg.Utility.Authorization
{
    /// <summary>
    /// Positively verifies a presented api key against the configured one.
    /// The presence of the "X-API-Key" header is never proof of authentication,
    /// the value itself always has to be compared.
    /// </summary>
    public static class ApiKeyValidator
    {
        public static bool IsValidApiKey(string? presentedApiKey, string? configuredApiKey)
        {
            if (string.IsNullOrWhiteSpace(presentedApiKey) || string.IsNullOrWhiteSpace(configuredApiKey))
            {
                return false;
            }

            // Fixed time comparison so an attacker cannot recover the key byte by byte.
            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(presentedApiKey),
                Encoding.UTF8.GetBytes(configuredApiKey));
        }
    }
}