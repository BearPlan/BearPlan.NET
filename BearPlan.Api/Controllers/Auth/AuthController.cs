using Asp.Versioning;
using BearPlan.Api.Controllers.Common;
using BearPlan.Common.Enums;
using BearPlan.Common.Global;
using BearPlan.Common.MultiLanguage.Resources;
using BearPlan.Core;
using BearPlan.Core.Attributes;
using BearPlan.Core.Caches;
using BearPlan.Core.ConfigOptions;
using BearPlan.Core.Enums;
using BearPlan.Core.Exception;
using BearPlan.Core.Extensions;
using BearPlan.Core.Global;
using BearPlan.Core.Helper;
using BearPlan.Core.IdGenerator;
using BearPlan.Core.Utils;
using BearPlan.Core.WebApp;
using BearPlan.Entity.Core.Manage;
using BearPlan.Entity.Core.System;
using BearPlan.IBusiness.Core.Manage;
using BearPlan.IBusiness.Core.System;
using BearPlan.Infrastructure.Authentication;
using BearPlan.Models.Auth;
using BearPlan.Models.Core.Permission.User;
using IP2Region.Net.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BearPlan.Api.Controllers.Auth;

/// <summary>
/// 授权管理
/// </summary>
[Route("/api/[controller]/[action]")]
public class AuthController : BaseApiController
{
    #region 构造函数

    public AuthController(IUserService userService, IPermissionService permissionService,
        IOnlineUserService onlineUserService, IQueuedEmailService queuedEmailService,
        ITokenService tokenService, ITokenBlacklistService tokenBlacklistService,
        IRedisSubscriber redisSubscriber, ISmsService smsService,
        IUserWeiXinService userWeiXinService)
    {
        _userService = userService;
        _permissionService = permissionService;
        _onlineUserService = onlineUserService;
        _queuedEmailService = queuedEmailService;
        _tokenService = tokenService;
        _tokenBlacklistService = tokenBlacklistService;
        _redisSubscriber = redisSubscriber;
        _smsService = smsService;
        _userWeiXinService = userWeiXinService;
    }

    #endregion

    #region 字段

    private readonly IUserService _userService;
    private readonly IPermissionService _permissionService;
    private readonly IOnlineUserService _onlineUserService;
    private readonly IQueuedEmailService _queuedEmailService;
    private readonly ITokenService _tokenService;
    private readonly ITokenBlacklistService _tokenBlacklistService;
    private readonly IRedisSubscriber _redisSubscriber;
    private readonly ISmsService _smsService;
    private readonly IUserWeiXinService _userWeiXinService;

    #endregion

    #region 内部接口

    /// <summary>
    /// 获取验证码
    /// </summary>
    /// <returns></returns>
    [HttpGet]
    [AllowAnonymous]
    [ApiVersion((int)VersionEnum.Pc, Deprecated = false)]
    public async Task<CaptchaDTO> CaptchaAsync()
    {
        var showCaptcha = true; //是否显示验证码
        var captchaOptions = App.GetOptions<CaptchaOptions>();
        if (captchaOptions.Threshold > 0)
        {
            var thresholdCacheKey =
                GlobalConstants.CachePrefix.Threshold + App.HttpContext.Connection.RemoteIpAddress;
            var failedThreshold = await App.Cache.GetAsync<int>(thresholdCacheKey);
            if (failedThreshold <= 0)
            {
                failedThreshold = 1;
                await App.Cache.SetAsync(thresholdCacheKey, failedThreshold,
                    TimeSpan.FromSeconds(captchaOptions.TimeOut), null);
            }

            showCaptcha = failedThreshold > captchaOptions.Threshold;
        }


        var (imgBytes, code) = SixLaborsImageHelper.BuildVerifyCode(captchaOptions.ImgWidth,
            captchaOptions.ImgHeight,
            captchaOptions.FontSize, captchaOptions.KeyLength);
        var img = ImgHelper.ToBase64StringUrl(imgBytes);
        var captchaId = GlobalConstants.CachePrefix.CaptchaId +
                        IdHelper.NextId().ToString().Base64Encode();
        await App.Cache.SetAsync(captchaId, code, TimeSpan.FromMinutes(2), null);
        var model = new CaptchaDTO
        {
            Img = img,
            CaptchaId = captchaId,
            ShowCaptcha = showCaptcha
        };

        return model;
    }


    /// <summary>
    /// 用户登录
    /// </summary>
    /// <param name="param"></param>
    /// <returns></returns>
    [HttpPost]
    [AllowAnonymous]
    [ApiVersion((int)VersionEnum.Pc, Deprecated = false)]
    public async Task<LoginToken> Login([FromBody] LoginParam param, ApiVersion version)
    {
        var loginFailedLimitOptions = App.GetOptions<LoginFailedLimitOptions>();
        var attempsCacheKey = GlobalConstants.CachePrefix.Attempts + App.HttpContext.Connection.RemoteIpAddress +
                              param.UserName;
        LoginAttempt loginAttempt = null;
        if (loginFailedLimitOptions.Enabled)
        {
            loginAttempt = await App.Cache.GetAsync<LoginAttempt>(attempsCacheKey);
            if (loginAttempt.IsNull())
            {
                loginAttempt = new LoginAttempt { Count = 0, IsLocked = false, LockUntil = DateTime.MinValue };
                await App.Cache.SetAsync(attempsCacheKey, loginAttempt,
                    TimeSpan.FromSeconds(loginFailedLimitOptions.Lockout), null);
            }

            if (loginAttempt.IsLocked && DateTime.Now < loginAttempt.LockUntil)
            {
                // 可以实施账户锁定时，通过邮件或短信通知用户。
                // 可以实施账户锁定后要求管理员手动解锁
               throw new BusException(string.Format(Language.Error_AccountLockedWithUnlockTime_Arg0,
                    loginAttempt.LockUntil.ToString("yyyy-MM-dd HH:mm:ss")));
            }
        }


        var captchaOptions = App.GetOptions<CaptchaOptions>();
        var showCaptcha = true; //是否显示验证码
        var thresholdCacheKey = GlobalConstants.CachePrefix.Threshold + App.HttpContext.Connection.RemoteIpAddress;
        var failedThreshold = 0;
        if (captchaOptions.Threshold > 0)
        {
            failedThreshold = await App.Cache.GetAsync<int>(thresholdCacheKey);
            if (failedThreshold <= 0)
            {
                failedThreshold = 1;
                await App.Cache.SetAsync(thresholdCacheKey, failedThreshold,
                    TimeSpan.FromSeconds(captchaOptions.TimeOut), null);
            }

            showCaptcha = failedThreshold > captchaOptions.Threshold;
        }


        if (App.GetOptions<SystemOptions>().RunMode != RunMode.Dev && showCaptcha)
        {
            if (param.Captcha.IsNullOrEmpty())
            {
               throw new BusException(ValidationError.Required(param, nameof(param.Captcha)));
            }

            if (param.CaptchaId.IsNullOrEmpty())
            {
               throw new BusException(ValidationError.Required(param, nameof(param.CaptchaId)));
            }


            var code = await App.Cache.GetAsync<string>(param.CaptchaId);
            if (code.IsNullOrEmpty())
            {
               throw new BusException(Language.Error_VerificationCodeExpired,450);
            }

            if (!code.Equals(param.Captcha))
            {
                if (captchaOptions.Threshold > 0)
                {
                    failedThreshold++;
                    await App.Cache.SetAsync(thresholdCacheKey, failedThreshold,
                        TimeSpan.FromSeconds(captchaOptions.TimeOut),
                        null);
                }

               throw new BusException(Language.Error_InvalidVerificationCode, 450);
            }
        }

        var userDto = await _userService.QueryByNameAsync(param.UserName);
        if (userDto == null)
        {
            if (captchaOptions.Threshold > 0)
            {
                failedThreshold++;
                await App.Cache.SetAsync(thresholdCacheKey, failedThreshold,
                    TimeSpan.FromSeconds(captchaOptions.TimeOut),
                    null);
            }

           throw new BusException(Language.Error_UserNotFound);
        }

        var rsaOptions = App.GetOptions<RsaOptions>();
        var password = new RsaHelper(rsaOptions.PrivateKey, rsaOptions.PublicKey).Decrypt(param.Password);
        if (!BCryptHelper.Verify(password, userDto.Password))
        {
            if (captchaOptions.Threshold > 0)
            {
                failedThreshold++;
                await App.Cache.SetAsync(thresholdCacheKey, failedThreshold,
                    TimeSpan.FromSeconds(captchaOptions.TimeOut),
                    null);
            }

            if (loginFailedLimitOptions.Enabled && loginAttempt != null)
            {
                loginAttempt.Count++;
                if (loginAttempt.Count >= loginFailedLimitOptions.MaxAttempts)
                {
                    loginAttempt.IsLocked = true;
                    loginAttempt.LockUntil = DateTime.Now.AddSeconds(loginFailedLimitOptions.Lockout);
                }


                await App.Cache.SetAsync(attempsCacheKey, loginAttempt,
                    TimeSpan.FromSeconds(loginFailedLimitOptions.Lockout), null);
            }

            return loginFailedLimitOptions.Enabled
                ? throw new BusException(Language.Error_InvalidPasswordWithLockWarning)
                : throw new BusException(Language.Error_InvalidPassword);
        }

        if (!userDto.Enabled)
        {
            if (captchaOptions.Threshold > 0)
            {
                failedThreshold++;
                await App.Cache.SetAsync(thresholdCacheKey, failedThreshold,
                    TimeSpan.FromSeconds(captchaOptions.TimeOut),
                    null);
            }

           throw new BusException(Language.Error_UserNotActivated);
        }

        await App.Cache.RemoveAsync(param.CaptchaId);
        await App.Cache.RemoveAsync(thresholdCacheKey);
        await App.Cache.RemoveAsync(attempsCacheKey);
        var netUser = await _userService.GetInfoAsync(userDto.Id);
        var result = await LoginResult(netUser, false, (VersionEnum)version.MajorVersion, GetDeviceId());
        return result.LoginToken;
    }

    [HttpGet]
    [AllowAnonymous]
    [ApiVersion((int)VersionEnum.Pc, Deprecated = false)]
    public async Task<LoginToken> RefreshTokenAsync(string refreshToken, ApiVersion version)
    {

        // ========================== 官网（Official）逻辑 ==========================
        if (version.MajorVersion == (int)VersionEnum.Site)
        {
            // 官网必须从 Cookie 读取 HttpOnly refreshToken
            var cookieToken = Request.Cookies["refresh_token"];

            if (!string.IsNullOrWhiteSpace(cookieToken))
            {
                refreshToken = cookieToken;
            }
            else
            {
                // Cookie 中没有 refreshToken，需要从 Body 兜底
           
        }

        if (string.IsNullOrWhiteSpace(refreshToken))
                throw new BusException("RefreshToken 不存在", httpStatusCode: StatusCodes.Status403Forbidden);
        }

        // ========================== 1. Redis 查 refresh 信息 ==========================
        var info = await App.Cache.GetAsync<RefreshTokenCacheModel>(GlobalConstants.CachePrefix.RefreshKey + refreshToken);
        if (info == null)
            throw new BusException("RefreshToken 已失效或不存在", httpStatusCode: StatusCodes.Status403Forbidden);

        // ========================== 2. ROTATION：删除旧 refreshToken 与同设备在线缓存 ==========================
        // 在线缓存 key 与写入侧（LoginResult）三段一致，含 ApiVersion 段
        await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.BuildOnlineKey(info.UserId, info.ApiVersion, info.DeviceId));
        await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.RefreshKey + refreshToken);

        // ========================== 3. 查用户 ==========================
        var user = await _userService.GetInfoAsync(info.UserId);
        if (user == null)
            throw new BusException("用户不存在", httpStatusCode: StatusCodes.Status401Unauthorized);

        // ========================== 4. LoginResult（传入 deviceId / version） ==========================
        // 刷新链路按字符串客户端类型回退为 VersionEnum，保留路由分支判断能力
        var refreshVersion = Enum.TryParse<VersionEnum>(info.ApiVersion, out var v) ? v : VersionEnum.Def;
        var login = await LoginResult(user, true, refreshVersion, info.DeviceId);
        return login.LoginToken;
    }



    [HttpGet]
    [Online]
    [ApiVersion((int)VersionEnum.Pc, Deprecated = false)]
    public async Task<JwtUserInfo> GetInfoAsync()
    {
        var httpUser = App.HttpUser;
        if (httpUser.IsNull() || httpUser.Id == 0)
        {
           throw new BusException(Language.Error_TokenExpired);
        }

        var netUser = await _userService.GetInfoAsync(httpUser.Id);

        var authCodeList = await _permissionService.GetAuthCodeAsync(netUser.Id, httpUser.ApiVersion);


        var jwtUserInfo = await _onlineUserService.CreateJwtUserAsync(netUser, authCodeList);
        return jwtUserInfo;
    }


    ///// <summary>
    ///// 获取邮箱验证码，申请变更邮箱
    ///// </summary>
    ///// <param name="emailCodeDto"></param>
    ///// <returns></returns>
    //[HttpPost]
    //public async Task<ActionResult> ResetEmailCode([FromBody] EmailCodeDto emailCodeDto)
    //{
  

    //    var result = await _queuedEmailService.ResetEmailCode(emailCodeDto.Email, "EmailVerificationCode");
    //    return Ok(result);
    //}


    /// <summary>
    /// 系统用户登出
    /// </summary>
    /// <returns></returns>
    [HttpDelete]
    [ApiVersion((int)VersionEnum.Pc, Deprecated = false)]
    public async Task LogoutAsync([FromQuery] string refreshToken)
    {
        //清理缓存
        var httpUser = App.HttpUser;
        if (httpUser.IsNotNull())
        {
            // 在线缓存按 userId + 客户端类型 + 设备ID 三段删除，与登录写入侧同一构造出处
            await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.BuildOnlineKey(
                httpUser.Id, httpUser.ApiVersion, httpUser.DeviceId));
            await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.UserInfoById +
                                        httpUser.Id.ToString().ToMd5String16());
            await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.UserMenuById +
                                        httpUser.Id.ToString().ToMd5String16());
            await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.UserAuthCodes +
                                        httpUser.Id.ToString().ToMd5String16());
            await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.UserAuthUrls +
                                        httpUser.Id.ToString().ToMd5String16());
            await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.UserDataScopeById +
                                        httpUser.Id.ToString().ToMd5String16());
            await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.RefreshKey + refreshToken);
            await _tokenBlacklistService.AddAsync(new Entity.Core.System.TokenBlacklist
            {
                AccessToken = httpUser.JwtToken.ToMd5String16(),
                RefreshToken= refreshToken
            });


        }

    }


    /// <summary>
    /// swagger登录
    /// </summary>
    /// <param name="swaggerLoginParam"></param>
    /// <returns></returns>
    [HttpPost]
    [AllowAnonymous]
    [ApiVersion((int)VersionEnum.Def, Deprecated = false)]
    public async Task SwaggerLoginAsync([FromBody] SwaggerLoginParam swaggerLoginParam)
    {
      

        var userDto = await _userService.QueryByNameAsync(swaggerLoginParam.Username);
        if (userDto == null)
        {
            throw new BusException(Language.Error_UserNotFound);
        }

        var rsaOptions = App.GetOptions<RsaOptions>();
        var password =
            new RsaHelper(rsaOptions.PrivateKey, rsaOptions.PublicKey).Decrypt(swaggerLoginParam.Password);
        if (!BCryptHelper.Verify(password, userDto.Password))
        {
            throw new BusException(Language.Error_InvalidPassword);
        }


        if (!userDto.Enabled)
        {
            throw new BusException (Language.Error_UserNotActivated);
        }

        App.HttpContext.Session.SetInt32("swagger-key", 1);
    }

    #endregion

    #region 私有方法

    /// <summary>
    /// 从请求头读取设备ID，用于多端在线区分与定向推送
    /// </summary>
    private string GetDeviceId() => Request.Headers["device-id"].ToString();

    /// <summary>
    /// 登录或刷新token相应结果
    /// </summary>
    /// <param name="user"></param>
    /// <param name="isRefresh"></param>
    /// <param name="deviceId">设备ID，用于多端在线区分；为空时回退到客户端类型</param>
    /// <param name="swaggerVersion"></param>
    /// <returns></returns>
    private async Task<LoginDTO> LoginResult(UserInfo user, bool isRefresh, VersionEnum swaggerVersion, string deviceId)
    {
        // ---------------- 登录时加载权限 ----------------
        List<string> authCodes = new();
        if (!isRefresh)
        {
            authCodes = await _permissionService.GetAuthCodeAsync(user.Id, swaggerVersion.ToString());
            // 防御：部分登录路径的 user.Roles 可能未加载（为 null），null 条件运算避免 NRE；
            // 角色码同样按端范围过滤——端范围为空表示全端生效，否则须包含本次登录端
            authCodes.AddRange(user.Roles?
                .Where(r => r.Versions.IsNullOrEmpty() || r.Versions.Contains(swaggerVersion))
                .Select(r => r.AuthCode) ?? Array.Empty<string>());
        }

        var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";

        // JWT 用户信息（角色 + 权限）
        var jwtUserInfo = await _onlineUserService.CreateJwtUserAsync(user, authCodes);

        // 登录用户基本信息（UserId、TenantId 等）
        var loginUserInfo = await _onlineUserService.SaveLoginUserAsync(jwtUserInfo, remoteIp, swaggerVersion, deviceId);

        // ---------------- 生成 Token（login / refresh） ----------------
        var token = await _tokenService.IssueTokenAsync(loginUserInfo, isRefresh);

        // loginUserInfo 保存 accessToken，用于在线状态
        loginUserInfo.AccessToken = token.AccessToken;
        loginUserInfo.RefreshToken = token.RefreshToken;
        // ---------------- 保存在线状态（userId + 客户端类型 + 设备ID 三段定位，支持多端同时在线） ----------------
        var onlineKey = GlobalConstants.CachePrefix.BuildOnlineKey(loginUserInfo.UserId, swaggerVersion.ToString(), deviceId);
        await App.Cache.SetAsync(onlineKey, loginUserInfo, TimeSpan.FromHours(2), CacheExpireType.Absolute);

        // ---------------- 官网平台写入 Cookie（如果是登录或刷新都写） ----------------
        if (swaggerVersion == VersionEnum.Site)
        {
            Response.Cookies.Append(
                "refresh_token",
                token.RefreshToken,
                new CookieOptions
                {
                    HttpOnly = true,
                    Secure = true,
                    SameSite = SameSiteMode.Lax,
                    Expires = DateTimeOffset.Now.AddHours(token.RefreshTokenExpires * 3600)
                }
            );
        }

        // ---------------- 返回结果 ----------------
        if (isRefresh)
        {
            return new LoginDTO
            {
                LoginToken = token,
                User = jwtUserInfo
            };
        }
        else
        {
            return new LoginDTO
            {
                LoginToken = token
            };
        }
    }

    #endregion

    #region 微信扫码登录

    /// <summary>
    /// 微信扫码登录 SSE 流：订阅扫码状态变更并实时推送给浏览器
    /// </summary>
    /// <remarks>
    /// 前端用原生 EventSource 连接本接口，收到 data 为状态字符串（waiting/scanned/confirmed/unbound/expired）。
    /// 状态来源：微信扫码回调 → CustomMessageHandler 更新 Redis 状态 + Pub/Sub 通知 → 本接口推送。
    /// </remarks>
    /// <param name="ticket">扫码会话标识（CreateQrcode 返回）</param>
    [HttpGet]
    [AllowAnonymous]
    [NotAudit]
    [NotCors]
    [NotFormatResponse]
    [ApiVersion((int)VersionEnum.Pc, Deprecated = false)]
    public async Task QrLoginStream(string ticket)
    {
        if (string.IsNullOrEmpty(ticket))
        {
            throw new BusException("ticket 不能为空");
        }

        Response.ContentType = "text/event-stream";
        Response.Headers["Cache-Control"] = "no-cache";
        Response.Headers["Connection"] = "keep-alive";
        // 关闭响应缓冲，保证分块实时写到客户端
        Response.Headers["X-Accel-Buffering"] = "no";

        var statusKey = GlobalConstants.CachePrefix.WeixinScanStatus + ticket;
        var notifyChannel = GlobalConstants.CachePrefix.WeixinScanNotify + ticket;

        // SSE 写入辅助：每条消息按 "data: xxx\n\n" 格式输出并立即刷新
        async Task WriteEventAsync(string data)
        {
            ConsoleHelper.WriteLine($"扫描结果 {data}");
            await Response.WriteAsync($"data: {data}\n\n");
            await Response.Body.FlushAsync();
        }

        // 处理状态：确认/未绑定/过期等终态推送后结束连接；非终态仅推送
        async Task<bool> HandleStatusAsync(string status)
        {
            await WriteEventAsync(status);
            // Unbound 可能带 openId 后缀（Unbound:{openId}），终态判断取冒号前的状态名
            var state = status.Split(':')[0];
            return state is nameof(ScanLoginStatus.Confirmed)
                or nameof(ScanLoginStatus.Unbound)
                or nameof(ScanLoginStatus.Expired);
        }

        // 1. 先查当前状态，处理「SSE 建立前已扫码」的竞态
        var current = await App.Cache.GetAsync<string>(statusKey);
        if (current.IsNullOrEmpty())
        {
            // 状态缓存不存在说明二维码已失效或 ticket 非法
            await WriteEventAsync(nameof(ScanLoginStatus.Expired));
            return;
        }

        if (await HandleStatusAsync(current))
        {
            return;
        }

        // 2. 订阅 Redis 通道，监听后续扫码状态变更
        var tcs = new TaskCompletionSource<bool>();
        var cts = CancellationTokenSource.CreateLinkedTokenSource(HttpContext.RequestAborted);
        cts.Token.Register(() => tcs.TrySetResult(false));

        // 回调提为局部变量：连接结束时需传同一实例退订（SE.Redis 按实例匹配），
        // 防止客户端断开后回调悬挂——那会在后续推送时向已 dispose 的响应写入并抛
        // ObjectDisposedException（async void 回调未被管线捕获，直接冲垮进程）
        Action<string> onNotify = async message =>
        {
            // 连接已断开（客户端 abort / 请求已释放）：不再写响应，直接结束等待
            if (cts.IsCancellationRequested)
            {
                tcs.TrySetResult(false);
                return;
            }
            try
            {
                // 收到状态变更：终态推送后结束连接
                if (await HandleStatusAsync(message))
                {
                    tcs.TrySetResult(true);
                }
            }
            catch (ObjectDisposedException)
            {
                // 写入与断开存在竞态：响应已随连接释放，推送无人接收，静默结束
                tcs.TrySetResult(false);
            }
            catch (Exception e)
            {
                // 推送写入失败不应中断进程：记录后结束本次 SSE 等待
                Console.Error.WriteLine($"[QrLoginStream] 推送扫码状态失败: {e.Message}");
                tcs.TrySetResult(false);
            }
        };
        await _redisSubscriber.SubscribeAsync(notifyChannel, onNotify);

        // 3. 等待扫码事件或客户端断开
        await tcs.Task;

        // 4. 连接结束：退订 Redis 通道，消除悬挂回调与订阅泄漏
        await _redisSubscriber.UnsubscribeAsync(notifyChannel, onNotify);
    }

    /// <summary>
    /// 发送短信验证码
    /// </summary>
    /// <remarks>
    /// 先校验图形验证码（防止短信接口被刷），再校验手机号格式、按手机号做发送冷却（防刷），
    /// 生成 6 位验证码写入缓存。是否真实发送短信由 AliSmsOptions.IsEnable 控制：关闭时返回固定验证码 123457，便于联调。
    /// </remarks>
    /// <param name="mobile">手机号</param>
    /// <param name="captcha">图形验证码（由 CaptchaAsync 生成）</param>
    /// <param name="captchaId">图形验证码会话 Id（由 CaptchaAsync 返回）</param>
    [HttpGet]
    [AllowAnonymous]
    [NotAudit]
    [ApiVersion((int)VersionEnum.Pc, Deprecated = false)]
    public async Task<bool> SendSmsCodeAsync(string mobile, string captcha, string captchaId)
    {
        return await _smsService.SendVerificationCodeAsync(mobile, captcha, captchaId);
    }

    /// <summary>
    /// 手机号验证码登录
    /// </summary>
    /// <remarks>
    /// 校验缓存中的短信验证码（一次性，校验后立即删除）；手机号未注册时自动注册并登录。
    /// 复用 LoginResult 签发 Token，与账号密码登录、扫码登录共用同一套令牌体系。
    /// </remarks>
    /// <param name="param">手机号 + 短信验证码</param>
    /// <param name="version">API 版本（由路由注入，决定 Token 的 ApiVersion 声明）</param>
    [HttpPost]
    [AllowAnonymous]
    [NotAudit]
    [ApiVersion((int)VersionEnum.Pc, Deprecated = false)]
    public async Task<LoginToken> LoginByPhone([FromBody] PhoneLoginParam param, ApiVersion version)
    {
        // 从缓存取出验证码并校验：key 为 sms:captcha:{phone}
        var codeKey = GlobalConstants.CachePrefix.SmsCode + param.Phone;
        var cacheCode = await App.Cache.GetAsync<string>(codeKey);
        if (string.IsNullOrEmpty(cacheCode) || param.Code != cacheCode)
        {
            throw new BusException("验证码不正确或已失效");
        }
        // 一次性凭证：校验通过后立即删除，防止验证码被重复使用
        await App.Cache.RemoveAsync(codeKey);

        // 查找用户（手机号登录时手机号即用户名），不存在则自动注册
        var user = await _userService.QueryByUserNameAsync(param.Phone);
        if (user == null)
        {
            // 复用 AddAsync（已处理唯一性校验、默认密码 BCrypt、角色关联）
            var tail = param.Phone.Length >= 4 ? param.Phone[^4..] : param.Phone;
            var userId = await _userService.AddAsync(new UpdateUserParam
            {
                UserName = param.Phone,
                NickName = $"用户{tail}",
                Phone = param.Phone,
                // Email 有 NOT NULL 约束，手机号注册无邮箱，用雪花 ID 生成唯一占位值
                Email = "",
                DeptId = 99,
                RoleIds = new List<long> { 99 },
                Enabled = true
            });
            // 避免前端紧跟的 GetInfo 鉴权查询失败导致用户信息显示为空。
            user = await _userService.GetInfoAsync(userId);
            for (int i = 0; i < 3 && (user == null || string.IsNullOrEmpty(user.NickName)); i++)
            {
                await Task.Delay(100 * (i + 1)); 
                user = await _userService.GetInfoAsync(userId);
            }
        }

        if (!user.Enabled)
        {
            throw new BusException("账号未激活，请联系管理员");
        }

        // 携带扫码绑定凭证（SSE Unbound:{bindToken} 下发）：换取真实 openId 绑定到当前登录用户，
        // 之后该微信扫码即可直接登录；凭证过期/伪造时静默跳过，不阻断正常登录
        if (!string.IsNullOrEmpty(param.OpenId))
        {
            await BindWeixinAsync(param.OpenId, user.Id);
        }

        // 复用统一签发逻辑，与账号密码登录一致
        var result = await LoginResult(user, false, (VersionEnum)version.MajorVersion, GetDeviceId());
        return result.LoginToken;
    }

    /// <summary>
    /// 凭扫码绑定凭证把微信绑定到指定用户（LoginByPhone 登录成功后调用）。
    /// 凭证一次性：换取真实 openId 后立即删除；openId 已有记录则补 UserId，否则新建绑定记录。
    /// </summary>
    /// <param name="bindToken">扫码回调经 SSE 下发的一次性绑定凭证（非 openId 本身）</param>
    /// <param name="userId">当前登录用户 Id</param>
    private async Task BindWeixinAsync(string bindToken, long userId)
    {
        var bindKey = GlobalConstants.CachePrefix.WeixinScanBind + bindToken;
        var openId = await App.Cache.GetAsync<string>(bindKey);
        if (string.IsNullOrEmpty(openId))
        {
            return;
        }
        await App.Cache.RemoveAsync(bindKey);

        var exists = await _userWeiXinService.GetIQueryable(x => x.OpenId == openId).AnyAsync();
        if (exists)
        {
            await _userWeiXinService.UpdateAsync(x => x.OpenId == openId,
                x => new UserWeiXin { UserId = userId });
        }
        else
        {
            await _userWeiXinService.AddAsync(new UserWeiXin
            {
                OpenId = openId,
                UserId = userId,
                NickName = string.Empty,
                AvatarUrl = string.Empty,
                Subscribe = 0,
                CreateTime = DateTime.Now
            });
        }
    }

    /// <summary>
    /// 微信扫码登录确认：凭 ticket 换取登录 Token
    /// </summary>
    /// <remarks>
    /// 浏览器通过 SSE 收到 confirmed 状态后调用本接口。一次性凭证（weixin:scan:login:{ticket}）读取后立即删除，
    /// 避免凭证被重复使用。
    /// </remarks>
    /// <param name="ticket">扫码会话标识（CreateQrcode 返回）</param>
    [HttpGet]
    [AllowAnonymous]
    [NotAudit]
    [ApiVersion((int)VersionEnum.Pc, Deprecated = false)]
    public async Task<LoginToken> LoginByWeixin(string ticket)
    {
        if (string.IsNullOrEmpty(ticket))
        {
            throw new BusException("ticket 不能为空");
        }

        var loginTicketKey = GlobalConstants.CachePrefix.WeixinScanLogin + ticket;
        var loginTicket = await App.Cache.GetAsync<WeixinScanLoginTicket>(loginTicketKey);
        if (loginTicket == null)
        {
            throw new BusException("扫码登录凭证不存在或已失效");
        }

        // 一次性凭证：读取后立即删除，防止重复换 Token
        await App.Cache.RemoveAsync(loginTicketKey);

        var user = await _userService.GetInfoAsync(loginTicket.UserId);
        if (user == null)
        {
            throw new BusException("用户不存在");
        }

        // 扫码登录凭证中的客户端类型为字符串，回退为 VersionEnum 保留路由分支判断能力
        var ticketVersion = Enum.TryParse<VersionEnum>(loginTicket.ApiVersion, out var tv) ? tv : VersionEnum.Pc;
        var result = await LoginResult(user, false, ticketVersion, GetDeviceId());
        return result.LoginToken;
    }

    #endregion
}
