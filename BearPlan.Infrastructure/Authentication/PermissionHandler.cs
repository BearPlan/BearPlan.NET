using BearPlan.Core.Attributes;
using BearPlan.Core.Enums;
using BearPlan.Core.Extensions;
using BearPlan.Core.Global;
using BearPlan.Core.WebApp;
using BearPlan.Core;
using BearPlan.Core.ConfigOptions;
using BearPlan.Common.Enums;
using BearPlan.IBusiness;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using BearPlan.Common.Global;

namespace BearPlan.Infrastructure.Authentication;

/// <summary>
/// 自定义授权处理器
/// </summary>
public class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    /// <summary>
    /// 验证方案提供对象
    /// </summary>
    public IAuthenticationSchemeProvider Schemes { get; set; }

    private readonly IPermissionService _permissionService;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IUserService _userService;
    private readonly ISettingService _settingService;
    private readonly IOnlineUserService _onlineUserService;
    private readonly ITokenBlacklistService _tokenBlacklistService;
    private readonly ILogger<PermissionHandler> _logger;

    /// <summary>
    /// 构造函数
    /// </summary>
    /// <param name="schemes"></param>
    /// <param name="httpContextAccessor"></param>
    /// <param name="permissionService"></param>
    /// <param name="userService"></param>
    /// <param name="settingService"></param>
    /// <param name="onlineUserService"></param>
    /// <param name="tokenBlacklistService"></param>
    /// <param name="logger"></param>
    public PermissionHandler(IAuthenticationSchemeProvider schemes, IHttpContextAccessor httpContextAccessor,
        IPermissionService permissionService, IUserService userService, ISettingService settingService,
        IOnlineUserService onlineUserService, ITokenBlacklistService tokenBlacklistService,
        ILogger<PermissionHandler> logger)
    {
        _httpContextAccessor = httpContextAccessor;
        Schemes = schemes;
        _permissionService = permissionService;
        _settingService = settingService;
        _userService = userService;
        _onlineUserService = onlineUserService;
        _tokenBlacklistService = tokenBlacklistService;
        _logger = logger;
    }

    // 重写异步处理程序
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        var isMatchRole = false;
        var httpContext = _httpContextAccessor?.HttpContext;
        //请求Url
        if (httpContext != null)
        {
            var requestPath = httpContext.Request.Path.Value?.ToLower();
            var requestMethod = httpContext.Request.Method.ToLower();
            if (requestPath == "/api/test/SearchOrder")
            {
                context.Succeed(requirement);
                return;
            }


            //判断请求是否停止
            var handlers = httpContext.RequestServices.GetRequiredService<IAuthenticationHandlerProvider>();
            foreach (var scheme in await Schemes.GetRequestHandlerSchemesAsync())
            {
                if (await handlers.GetHandlerAsync(httpContext, scheme.Name) is IAuthenticationRequestHandler
                        handler && await handler.HandleRequestAsync())
                {
                    context.Fail();
                    return;
                }
            }

            //判断请求是否拥有凭据，即有没有登录
            var defaultAuthenticate = await Schemes.GetDefaultAuthenticateSchemeAsync();
            if (defaultAuthenticate != null)
            {
                var result = await httpContext.AuthenticateAsync(defaultAuthenticate.Name);
                //result.Principal不为空代表http状态存在
                if (result is { Principal: not null })
                {
                    httpContext.User = result.Principal;

                    #region 判断jwt令牌是否已过期

                    //判断jwt令牌是否已过期
                    var expirationClaim =
                        httpContext.User.Claims.FirstOrDefault(s => s.Type == AuthConstants.JwtClaimTypes.Exp);
                    if (expirationClaim != null)
                    {
                        var expTime = Convert.ToInt64(expirationClaim.Value).TicksToDateTime();
                        var nowTime = DateTime.Now.ToLocalTime();
                        if (expTime < nowTime)
                        {
                            // 过期 token 仍持有三段 claim，可还原在线缓存 key 清理对应条目
                            await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.BuildOnlineKey(
                                App.HttpUser.Id, App.HttpUser.ApiVersion, App.HttpUser.DeviceId));
                            context.Fail();
                            return;
                        }
                    }

                    #endregion

                    #region 用户缓存信息是否已过期

                    // 在线缓存 key 与登录写入侧（LoginResult）同一构造出处，三段均来自 JWT claim
                    var onlineKey = GlobalConstants.CachePrefix.BuildOnlineKey(
                        App.HttpUser.Id, App.HttpUser.ApiVersion, App.HttpUser.DeviceId);
                    var loginUserInfo = await App.Cache.GetAsync<LoginUserInfo>(onlineKey);
                    if (loginUserInfo == null)
                    {
                        var tokenMd5 = App.HttpUser.JwtToken.ToMd5String16();
                        var tokenBlacklist = await _tokenBlacklistService.GetIQueryable(x => x.AccessToken == tokenMd5)
                            .FirstAsync();
                        if (tokenBlacklist.IsNotNull())
                        {
                            context.Fail();
                            return;
                        }

                        var netUser = await _userService.GetInfoAsync(App.HttpUser.Id);
                        if (netUser.IsNull())
                        {
                            context.Fail();
                            return;
                        }

                        // 缓存丢失兜底（Redis 清空 / 2h TTL 早于 JWT 过期）：复用登录侧 SaveLoginUserAsync
                        // 构造在线信息，避免保留第二份手写 LoginUserInfo 构造再次漂移
                        var remoteIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";
                        var jwtUserInfo = await _onlineUserService.CreateJwtUserAsync(netUser, new List<string>());
                        // 客户端类型为字符串，回退为 VersionEnum（与刷新链路 RefreshTokenAsync 处理一致）
                        var fallbackVersion = Enum.TryParse<VersionEnum>(App.HttpUser.ApiVersion, out var cacheVersion)
                            ? cacheVersion : VersionEnum.Def;
                        var onlineUser = await _onlineUserService.SaveLoginUserAsync(
                            jwtUserInfo, remoteIp, fallbackVersion, App.HttpUser.DeviceId);
                        onlineUser.AccessToken = App.HttpUser.JwtToken;
                        var isTrue = await App.Cache.SetAsync(
                            onlineKey, onlineUser, TimeSpan.FromHours(2), CacheExpireType.Absolute);
                        if (!isTrue)
                        {
                            context.Fail();
                            return;
                        }
                    }

                    #endregion

                    #region 开发环境下免鉴权

                    var noAuthenticationRequired =
                        await _settingService.GetSettingValue<bool>("NoAuthenticationRequired");
                    if (App.GetOptions<SystemOptions>().RunMode == RunMode.Dev && noAuthenticationRequired)
                    {
                        context.Succeed(requirement);
                        return;
                    }

                    #endregion

                    #region 验证IP是否发生变化

                    var ipClaim =
                        httpContext.User.Claims.FirstOrDefault(s => s.Type == AuthConstants.JwtClaimTypes.Ip);
                    if (ipClaim != null)
                    {
                        var remoteIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";
                        if (!remoteIp.Equals(ipClaim.Value))
                        {
                            //IP已发生变化，执行系统处理逻辑
                        }
                    }

                    #endregion

                    #region 验证用户Url访问权限

                    // 当前请求端（JWT claim 的客户端类型名），角色端范围判断的基准端
                    var currentVersion = Enum.TryParse<VersionEnum>(App.HttpUser.ApiVersion, out var requestVersion)
                        ? requestVersion
                        : VersionEnum.Def;
                    var urlAccessControlList = await _permissionService.GetUrlAccessControlAsync(
                        App.HttpUser.Id, App.HttpUser.ApiVersion);

                    if (urlAccessControlList.Any() && !requestPath.IsNullOrEmpty())
                    {
                        isMatchRole = urlAccessControlList.Any(x =>
                            x.Url.Equals(requestPath, StringComparison.CurrentCultureIgnoreCase) &&
                            x.Method.Equals(requestMethod, StringComparison.CurrentCultureIgnoreCase));
                    }

                    #endregion

                    #region 验证角色权限

                    if (!isMatchRole)
                    {
                        try
                        {
                            var netUser = await _userService.GetInfoAsync(App.HttpUser.Id);
                            // 角色端范围过滤：端范围为空表示全端生效（兼容存量角色），否则须包含当前请求端
                            var roleCodes = netUser.Roles
                                .Where(role => role.Versions.IsNullOrEmpty() ||
                                               role.Versions.Contains(currentVersion))
                                .Select(x => x.AuthCode).ToList();
                            if (context.Resource.IsNotNull())
                            {
                                var endpointFeature = (IEndpointFeature)((DefaultHttpContext)context.Resource)
                                    .Features.FirstOrDefault(x =>
                                        x.Key.FullName == typeof(IEndpointFeature).FullName).Value;
                                if (endpointFeature.Endpoint?.Metadata.FirstOrDefault(x =>
                                            x.GetType() == typeof(HasRoleAttribute)) is
                                        HasRoleAttribute
                                        authorize && authorize.AuthCodes.Any(roleCodes.Contains))
                                {
                                    isMatchRole = true;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "验证角色权限时发生错误");
                        }
                    }

                    #endregion

                    #region 验证按钮权限

                    if (!isMatchRole)
                    {
                        try
                        {
                            var authCodes =
                                await _permissionService.GetAuthCodeAsync(
                                    App.HttpUser.Id, App.HttpUser.ApiVersion);
                            if (context.Resource.IsNotNull())
                            {
                                var endpointFeature = (IEndpointFeature)((DefaultHttpContext)context.Resource)
                                    .Features.FirstOrDefault(x =>
                                        x.Key.FullName == typeof(IEndpointFeature).FullName).Value;
                                isMatchRole = true;
                                //TODO 权限
                                if (endpointFeature.Endpoint?.Metadata.FirstOrDefault(x =>
                                            x.GetType() == typeof(HasPermAttribute)) is
                                        HasPermAttribute
                                        authorize && authorize.AuthCodes.Any(authCodes.Contains))
                                {
                                    isMatchRole = true;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "验证按钮权限时发生错误");
                        }
                    }

                    #endregion

                    #region 用户在线则放行

                    if (!isMatchRole)
                    {
                        try
                        {
                            //在线特性，接口拥有OnlineAttribute 直接放行
                            if (context.Resource.IsNotNull())
                            {
                                var endpointFeature = (IEndpointFeature)((DefaultHttpContext)context.Resource)
                                    ?.Features.FirstOrDefault(x =>
                                        x.Key.FullName == typeof(IEndpointFeature).FullName).Value;
                                if (endpointFeature != null)
                                {
                                    var online =
                                        endpointFeature.Endpoint?.Metadata.FirstOrDefault(x =>
                                                x.GetType() == typeof(OnlineAttribute)) as
                                            OnlineAttribute;
                                    if (online.IsNotNull())
                                    {
                                        context.Succeed(requirement);
                                        return;
                                    }
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "验证在线标识权限时发生错误");
                        }
                    }

                    #endregion

                    if (!isMatchRole)
                    {
                        context.Fail();
                        return;
                    }


                    context.Succeed(requirement);
                    return;
                }
            }

            context.Fail();
            return;
        }

        context.Fail();
    }
}
