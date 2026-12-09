namespace  Ccs.Ppg.Utility.Authorization
{
    public enum CallerType
    {
        /// <summary>
        /// Caller identified by a validated bearer token. Role and tenant checks apply.
        /// </summary>
        User,

        /// <summary>
        /// Service to service caller identified by a validated api key. There is no user context,
        /// so the caller is restricted to the scopes explicitly granted to the api key.
        /// </summary>
        Service
    }
}