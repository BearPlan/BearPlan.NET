namespace BearPlan.Models.Auth;

#region 缓存模型
/// <summary>
/// 开放授权用户授权码缓存条目（客户端签发 code 时写入 Redis，兑换成功后立即删除）
/// </summary>
public class OpenSessionCacheModel
{
    /// <summary>
    /// 申请方应用ID（即插件市场表 Id）
    /// </summary>
    public long AppId { get; set; }

    /// <summary>
    /// 授权用户ID（签发用户授权码时的登录用户）
    /// </summary>
    public long UserId { get; set; }
}
#endregion

/// <summary>
/// 用户授权码签发结果（微信小程序 wx.login 的 code 概念；JSON 字段随项目默认 camelCase 序列化）
/// </summary>
public class OpenCodeDTO
{
    /// <summary>
    /// 用户授权码（一次性，传递给三方应用后由其服务端经 GetUserInfoAsync 兑换，兑换后立即失效）
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// 有效期（秒）
    /// </summary>
    public int ExpiresIn { get; set; }
}

/// <summary>
/// 换取应用访问令牌入参（三方应用服务端调用；对齐微信 getAccessToken：appid + secret，应用级令牌不绑定用户）
/// </summary>
public class OpenAccessTokenParam
{
    /// <summary>
    /// 应用ID（即插件市场表 Id）
    /// </summary>
    public long AppId { get; set; }

    /// <summary>
    /// 应用密钥（插件开放凭证，拥有者经插件市场凭证接口生成后发放）
    /// </summary>
    public string AppSecret { get; set; } = string.Empty;
}

/// <summary>
/// 应用访问令牌签发结果（概念对齐微信 getAccessToken 返回）
/// </summary>
public class OpenAccessTokenDTO
{
    /// <summary>
    /// 应用访问令牌（应用级凭证；有效期内重复获取复用同一值，三方侧可缓存，用于兑换用户信息时鉴权应用身份）
    /// </summary>
    public string AccessToken { get; set; } = string.Empty;

    /// <summary>
    /// 有效期（秒，固定值；期内复用，过期后重新凭 appid + appSecret 获取）
    /// </summary>
    public int ExpiresIn { get; set; }
}

/// <summary>
/// 兑换用户信息入参（三方应用服务端凭 code + accessToken 调用：code 定位授权用户，accessToken 鉴权应用身份）
/// </summary>
public class OpenUserInfoParam
{
    /// <summary>
    /// 用户授权码（客户端经 GetCodeAsync 签发，5 分钟有效、一次性）
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// 应用访问令牌（GetAccessTokenAsync 换发，须与应用自身 appid 匹配）
    /// </summary>
    public string AccessToken { get; set; } = string.Empty;
}

/// <summary>
/// 开放授权用户信息（脱敏出参：不含用户名、手机号、邮箱、权限等敏感字段；字段名保持平台自有命名，不对齐微信）
/// </summary>
public class OpenUserInfoDTO
{
    /// <summary>
    /// 用户ID（平台全局用户标识）
    /// </summary>
    public long UserId { get; set; }

    /// <summary>
    /// 应用内用户标识（微信 openid 语义）：由 appid + userId 经平台自有规则确定性派生（ud 前缀 + HMAC + Base62，恒定 24 位），
    /// 同一用户在不同应用下 openId 不同，同一用户在同一应用下恒定，三方应用以其关联自有用户体系
    /// </summary>
    public string OpenId { get; set; } = string.Empty;

    /// <summary>
    /// 昵称
    /// </summary>
    public string NickName { get; set; } = string.Empty;

    /// <summary>
    /// 头像路径
    /// </summary>
    public string Avatar { get; set; }
}
