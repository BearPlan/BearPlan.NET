using BearPlan.Common.Enums;
using BearPlan.Core.Pager;
using BearPlan.Core.WebApp;
using BearPlan.Models.Auth;
using BearPlan.Models.Core.Permission.User;

namespace BearPlan.IBusiness.Core.Permission;

/// <summary>
/// 在线用户接口
/// </summary>
public interface IOnlineUserService
{
    #region 基础接口

    /// <summary>
    /// 保存在线用户
    /// </summary>
    /// <param name="UserInfo"></param>
    /// <param name="remoteIp"></param>
    Task<LoginUserInfo> SaveLoginUserAsync(JwtUserInfo jwtUserInfo, string remoteIp, VersionEnum swaggerVersion, string deviceId);

    /// <summary>
    /// jwt用户信息
    /// </summary>
    /// <param name="UserInfo"></param>
    /// <param name="authCodeList"></param>
    /// <returns></returns>
    Task<JwtUserInfo> CreateJwtUserAsync(UserInfo UserInfo, List<string> authCodeList);


    /// <summary>
    /// 分页
    /// </summary>
    /// <param name="param"></param>
    /// <returns></returns>
    Task<PagedResults<OnlineUserDTO>> GetPageAsync(OnlineUserParam param);



    /// <summary>
    /// 强退单设备（按 userId + 客户端类型 + 设备ID 三段定位唯一在线条目）
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="apiVersion">客户端类型（VersionEnum 名，如 Pc）</param>
    /// <param name="deviceId">设备ID，无设备头时为空串</param>
    /// <returns></returns>
    Task DropOutAsync(long userId, string apiVersion, string deviceId);

    /// <summary>
    /// 强退指定用户的所有在线设备
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <returns></returns>
    Task DropOutAllAsync(long userId);

    #endregion
}
