using System.Security.Cryptography;
using System.Text;
using BearPlan.Core.IdGenerator;

namespace BearPlan.Common.Global;

public static class GlobalConstants
{
    /// <summary>
    /// 平台派生标识：形似微信 openid 的自有规则——前缀 + HMAC-SHA256(平台密钥, 输入) 截断 128 位 + Base62 补齐 22 位主体。
    /// 插件 Name 恒定 25 位（pg_）、openId 恒定 24 位（ud）；同输入恒定（确定性可复现）、异输入不撞（128 位熵）、
    /// 不可反推输入、跨系统不可复现（密钥仅本平台持有）
    /// </summary>
    public static class DerivedId
    {
        /// <summary>
        /// 派生标识主体固定长度（Base62 字符数）：128 位熵恒补齐到 22 位
        /// </summary>
        private const int BodyLength = 22;

        /// <summary>
        /// 插件标识前缀（插件唯一标识 Name），形如 pg_xxxx
        /// </summary>
        public const string PluginPrefix = "pg_";

        /// <summary>
        /// 用户标识前缀（三方应用内用户标识 openId），形如 udxxxx
        /// </summary>
        public const string UserPrefix = "ud";

        /// <summary>
        /// 平台派生密钥（一次性随机生成后固化；更换将使全部已发放派生标识失效，等同平台标识体系重置，须谨慎）
        /// </summary>
        private const string Secret = "c992bce6a28c1b473a2539343fecec6cd2704462199d6837d90b0c98d21210a4";

        /// <summary>
        /// 生成平台派生标识：前缀 + Base62(HMAC-SHA256(Secret, input) 截断 16 字节) 补齐 22 位主体
        /// （pg_ + 22 位 = 25 位，ud + 22 位 = 24 位）
        /// </summary>
        /// <param name="prefix">类型前缀（PluginPrefix / UserPrefix）</param>
        /// <param name="input">派生输入（如 "appId:userId"、插件雪花 Id）</param>
        public static string Generate(string prefix, string input)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(Secret));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(input));
            return prefix + Base62.Encode(hash[..16], BodyLength);
        }
    }

    /// <summary>
    /// 缓存Key常量
    /// </summary>
    public static class CachePrefix
    {
        /// <summary>
        /// 在线
        /// </summary>
        public const string OnlineKey = "online:";

        /// <summary>
        /// 在线用户缓存完整 Key 的唯一构造出处：online:{userId}:{apiVersion}:{deviceId}。
        /// 三段均来自 JWT claim（HttpUser / RefreshTokenCacheModel），登录写入与鉴权读取、
        /// 登出/强退/刷新轮换的删除必须全部经本方法拼装，防止多处拼串漂移导致写读 key 不一致；
        /// deviceId 允许为空（保留空段），写读两侧用同一方法即能命中
        /// </summary>
        /// <param name="userId">用户ID</param>
        /// <param name="apiVersion">客户端类型（VersionEnum 名，如 Pc）</param>
        /// <param name="deviceId">设备ID，无设备头时为空串</param>
        public static string BuildOnlineKey(long userId, string apiVersion, string deviceId)
            => $"{OnlineKey}{userId}:{apiVersion}:{deviceId}";

        public const string RefreshKey = "refresh:";
        /// <summary>
        /// 验证码
        /// </summary>
        public const string CaptchaId = "login:captcha:";

        /// <summary>
        /// 登录失败阈值
        /// </summary>
        public const string Threshold = "login:threshold:";

        /// <summary>
        /// 登录失败次数
        /// </summary>
        public const string Attempts = "login:attempts:";

        /// <summary>
        /// 邮箱验证码
        /// </summary>
        public const string EmailCaptcha = "email:captcha:";

        /// <summary>
        /// 用户信息
        /// </summary>
        public const string UserInfoById = "user:info:id:";

        /// <summary>
        /// 用户菜单
        /// </summary>
        public const string UserMenuById = "user:menu:id:";

        /// <summary>
        /// 用户权限标识
        /// </summary>
        public const string UserAuthCodes = "user:authCode:id:";

        /// <summary>
        /// 用户权限Url
        /// </summary>
        public const string UserAuthUrls = "user:authUrl:id:";

        /// <summary>
        /// 加载菜单根据PID
        /// </summary>
        public const string LoadMenusByPId = "menu:pid:";

        /// <summary>
        /// 加载菜单根据ID
        /// </summary>
        public const string LoadMenusById = "menu:id:";

        /// <summary>
        /// 全部菜单
        /// </summary>
        public const string LoadAllMenu = "menu:LoadAllMenu";
        /// <summary>
        /// 常量菜单
        /// </summary>
        public const string UserMenuConstant = "user:menu:constant";

        /// <summary>
        /// 加载设置信息
        /// </summary>
        public const string LoadSettingByName = "setting:name:";

        /// <summary>
        /// 用户数据权限
        /// </summary>
        public const string UserDataScopeById = "user:dataScope:id:";


        /// <summary>
        /// 加载字典详情信息
        /// </summary>
        public const string LoadDictDetailByDictId = "dict:detail:dictid:";

        /// <summary>
        /// 加载字典详情信息
        /// </summary>
        public const string LoadDictByName = "dict:name:";

        /// <summary>
        /// 微信二维码（按场景值隔离，场景值作为 key 后缀）
        /// </summary>
        public const string WeixinQrcode = "weixin:qrcode:";

        /// <summary>
        /// 微信扫码状态（按 ticket 隔离，值为 waiting/scanned/confirmed/unbound/expired）
        /// </summary>
        public const string WeixinScanStatus = "weixin:scan:status:";

        /// <summary>
        /// 微信扫码通知通道（按 ticket 隔离，用于 SSE 跨实例推送）
        /// </summary>
        public const string WeixinScanNotify = "weixin:scan:notify:";

        /// <summary>
        /// 微信扫码登录凭证（按 ticket 隔离，扫码成功后写入，换 Token 后立即删除）
        /// </summary>
        public const string WeixinScanLogin = "weixin:scan:login:";

        /// <summary>
        /// 微信扫码绑定凭证（按绑定 token 隔离，未绑定时写入，LoginByPhone 换取真实 openId 后立即删除）
        /// </summary>
        public const string WeixinScanBind = "weixin:scan:bind:";

        /// <summary>
        /// 短信验证码（按手机号隔离，登录校验通过后立即删除）
        /// </summary>
        public const string SmsCode = "sms:captcha:";

        /// <summary>
        /// 短信发送冷却锁（按手机号隔离，防止短时间内重复请求发码）
        /// </summary>
        public const string SmsLock = "sms:lock:";

        /// <summary>
        /// 开放授权用户授权码（按 code 隔离，值为授权应用与用户，GetAccessTokenAsync 兑换成功后立即删除）
        /// </summary>
        public const string OpenTempToken = "open:temp:";

        /// <summary>
        /// 开放授权应用访问令牌（按 AppId 隔离，值为 accessToken，2 小时内重复获取复用同一值）
        /// </summary>
        public const string OpenAppToken = "open:apptoken:";

        /// <summary>
        /// 开放授权凭证失败计数（按 AppId 隔离，窗口内失败达阈值后锁定令牌换取，防暴力探测密钥）
        /// </summary>
        public const string OpenAuthFail = "open:auth:fail:";
    }
}
