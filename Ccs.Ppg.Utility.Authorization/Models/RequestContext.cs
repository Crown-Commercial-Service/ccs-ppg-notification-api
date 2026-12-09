namespace  Ccs.Ppg.Utility.Authorization
{
    public class RequestContext
    {
        public int UserId { get; set; }

        public string ServiceClientId { get; set; }

        public int ServiceId { get; set; }

        public string UserName { get; set; }

        public string CiiOrganisationId { get; set; }

        public string IpAddress { get; set; }

        public string Device { get; set; }

        public List<string> Roles { get; set; }

        public RequestType RequestType { get; set; }

        public string RequestIntendedOrganisationId { get; set; }

        public string RequestIntendedUserName { get; set; }
        
        /// <summary>
        /// Scopes granted to the caller. Populated by the authentication pipeline only after the
        /// caller's credential has been validated, never read from request headers directly.
        /// </summary>
        public List<string> Scopes { get; set; } = new List<string>();
        
        /// <summary>
        /// Decided once by the authenticating middleware, after the credential has been validated.
        /// </summary>
        public CallerType CallerType { get; set; } = CallerType.User;

        /// <summary>
        /// Scopes granted to a <see cref="CallerType.Service"/> caller. Empty means no access.
        /// </summary>
        public List<string> ServiceScopes { get; set; } = new List<string>();
    }
}