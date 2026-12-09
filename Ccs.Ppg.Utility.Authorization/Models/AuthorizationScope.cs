namespace  Ccs.Ppg.Utility.Authorization
{
    /// <summary>
    /// Scopes granted by the authentication pipeline once the caller's credential has been validated.
    /// </summary>
    public static class AuthorizationScope
    {
        /// <summary>
        /// Granted only to service to service callers that presented a valid X-API-Key header.
        /// Authorization policies use this scope instead of the presence of the header itself.
        /// </summary>
        public const string ServiceClient = "SERVICE_CLIENT";
    }
}