using BearPlan.Common.Enums;
using BearPlan.Common.Global;
using BearPlan.Core;
using BearPlan.Core.Caches;
using BearPlan.Core.Extensions;
using BearPlan.Core.Global;
using BearPlan.Core.IdGenerator;
using BearPlan.Core.Pager;
using BearPlan.Core.WebApp;
using BearPlan.Models.Auth;
using BearPlan.Models.Core.Monitor;
using IP2Region.Net.Abstractions;
using Shyjus.BrowserDetection;

namespace BearPlan.Business.Core.Permission;

/// <summary>
/// 在线用户service
/// </summary>
public class OnlineUserService : IOnlineUserService
{
    #region 字段

    private readonly IBrowserDetector _browserDetector;
    private readonly ISearcher _ipSearcher;
    private readonly ICache _cache;

    #endregion

    #region 构造函数

    /// <summary>
    ///
    /// </summary>
    /// <param name="browserDetector"></param>
    /// <param name="searcher"></param>
    /// <param name="cache"></param>
    public OnlineUserService(IBrowserDetector browserDetector, ISearcher searcher, ICache cache)
    {
        _browserDetector = browserDetector;
        _ipSearcher = searcher;
        _cache = cache;
    }

    #endregion

    #region 基础方法

    /// <summary>
    /// 保存在线用户
    /// </summary>
    /// <param name="UserInfo"></param>
    /// <param name="remoteIp"></param>
    public async Task<LoginUserInfo> SaveLoginUserAsync(JwtUserInfo jwtUserInfo, string remoteIp, VersionEnum swaggerVersion, string deviceId)
    {
        var onlineUser = new LoginUserInfo
        {
            Id = IdHelper.NextId(),
            UserId = jwtUserInfo.User.Id,
            UserName = jwtUserInfo.User.UserName,
            NickName = jwtUserInfo.User.NickName,
            DeptId = jwtUserInfo.User.DeptId,
            DeptName = jwtUserInfo.User.Dept?.Name,
            Ip = remoteIp,
            Address = _ipSearcher.Search(remoteIp),
            OperatingSystem = _browserDetector.Browser?.OS,
            DeviceType = _browserDetector.Browser?.DeviceType,
            BrowserName = _browserDetector.Browser?.Name,
            Version = _browserDetector.Browser?.Version,
            ApiVersion = Enum.GetName(swaggerVersion),
            LoginTime = DateTime.Now,
            DeviceId= deviceId,
            TenantId = jwtUserInfo.User.TenantId,
        };
        return await Task.FromResult(onlineUser);
    }

    /// <summary>
    /// 创建Jwt对象
    /// </summary>
    /// <param name="UserInfo"></param>
    /// <param name="authCodes"></param>
    /// <returns></returns>
    public async Task<JwtUserInfo> CreateJwtUserAsync(UserInfo UserInfo, List<string> authCodes)
    {
        var jwtUser = new JwtUserInfo
        {
            User = UserInfo,
            Roles = UserInfo.Roles.Select(x => x.AuthCode).ToList(), AuthCodes = authCodes
        };
        return await Task.FromResult(jwtUser);
    }


    /// <summary>
    /// 分页
    /// </summary>
    /// <param name="param"></param>
    /// <returns></returns>
    public async Task<PagedResults<OnlineUserDTO>> GetPageAsync(OnlineUserParam param)
    {
        // 注意：登录写入缓存时的类型是 LoginUserInfo（见 AuthController/PermissionHandler），
        // 这里必须用 LoginUserInfo 读取，否则 RedisCache 反序列化得到的父类实例
        // 无法强转为子类 OnlineUserDTO，从而抛出 InvalidCastException。
        List<OnlineUserDTO> loginUserInfos = new List<OnlineUserDTO>();
        var arrayList = await _cache.ScriptEvaluateKeys(GlobalConstants.CachePrefix.OnlineKey);
        if (arrayList.Length > 0)
        {
            foreach (var item in arrayList)
            {
                var loginUserInfo = await _cache.GetAsync<LoginUserInfo>(item);
                if (loginUserInfo.IsNull()) continue;
                loginUserInfo.AccessToken = loginUserInfo.AccessToken.ToMd5String16();
                loginUserInfos.Add(App.Mapper.MapTo<OnlineUserDTO>(loginUserInfo));
            }
        }

        List<OnlineUserDTO> newOnlineUsers = new List<OnlineUserDTO>();
        if (loginUserInfos.Count > 0)
        {
            newOnlineUsers = loginUserInfos.Skip((param.PageIndex - 1) * param.PageSize)
                .Take(param.PageSize)
                .ToList();
        }

        return new PagedResults<OnlineUserDTO>
        {
            Data = newOnlineUsers,
            PagerInfo = new PagerInfo(param)
            {

                TotalRowCount = loginUserInfos.Count
            }
        };
    }

    /// <summary>
    /// 强退单设备：按三段精确构造在线缓存 key，删除在线条目与条目内 refreshToken
    /// </summary>
    /// <remarks>
    /// 强退只清缓存，不写 TokenBlacklist（黑名单仅用于登出链路）；
    /// 删 refreshToken 是为了切断续期：access 未过期前请求仍放行（PermissionHandler 缓存 miss 重建条目），
    /// 过期后 RefreshTokenAsync 查不到凭证返回 403，用户最终下线
    /// </remarks>
    public async Task DropOutAsync(long userId, string apiVersion, string deviceId)
    {
        var onlineKey = GlobalConstants.CachePrefix.BuildOnlineKey(userId, apiVersion, deviceId);
        var loginUserInfo = await _cache.GetAsync<LoginUserInfo>(onlineKey);
        if (loginUserInfo != null && !loginUserInfo.RefreshToken.IsNullOrEmpty())
        {
            await _cache.RemoveAsync(GlobalConstants.CachePrefix.RefreshKey + loginUserInfo.RefreshToken);
        }

        await _cache.RemoveAsync(onlineKey);
    }

    /// <summary>
    /// 强退所有设备：在线缓存 key 含客户端类型与设备段，无法由 userId 直接反推，
    /// 读取条目按 UserId 匹配后逐一下线（删在线条目 + refreshToken，不写 TokenBlacklist）
    /// </summary>
    public async Task DropOutAllAsync(long userId)
    {
        var keys = await _cache.ScriptEvaluateKeys(GlobalConstants.CachePrefix.OnlineKey);
        foreach (var key in keys)
        {
            var loginUserInfo = await _cache.GetAsync<LoginUserInfo>(key);
            if (loginUserInfo == null || loginUserInfo.UserId != userId) continue;

            if (!loginUserInfo.RefreshToken.IsNullOrEmpty())
            {
                await _cache.RemoveAsync(GlobalConstants.CachePrefix.RefreshKey + loginUserInfo.RefreshToken);
            }

            await _cache.RemoveAsync(key);
        }
    }

    

    #endregion
}
