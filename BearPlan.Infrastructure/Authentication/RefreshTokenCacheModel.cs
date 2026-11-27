namespace BearPlan.Infrastructure.Authentication
{
    public class RefreshTokenCacheModel
    {
        public long UserId { get; set; }

        /// <summary>
        /// 客户端类型（对应原 VersionEnum 的字符串形式）
        /// </summary>
        public string ApiVersion { get; set; }

        /// <summary>
        /// 设备ID，用于多端在线区分与定向推送
        /// </summary>
        public string DeviceId { get; set; }

        public long ExpiresAt { get; set; }
    }

}
