namespace  Ccs.Ppg.Utility.Cache.Config
{
    public class RedisCacheConfig
    {
        public bool IsEnabled { get; set; }
        public int ExpirationTimeInMinutes { get; set; }
        
        /// <summary>
        /// Prefix applied to every cache key of this service so that services sharing a Redis
        /// instance cannot read or overwrite each other's entries through colliding keys.
        /// </summary>
        public string KeyPrefix { get; set; } = string.Empty;
    }
}