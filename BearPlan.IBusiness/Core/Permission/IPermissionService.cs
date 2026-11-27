using BearPlan.Entity.Core.Permission.Role;
using BearPlan.Models.Auth;

namespace BearPlan.IBusiness.Core.Permission;

/// <summary>
/// 权限信息接口
/// </summary>
public interface IPermissionService : IBaseServices<Role>
{
    /// <summary>
    /// 获取权限标识符（按角色端范围过滤：角色端范围为空表示全端生效，否则须包含当前端才计入；
    /// apiVersion 传入客户端类型名如 "Pc"，同时参与缓存 key 区分多端）
    /// </summary>
    /// <param name="userId">用户Id</param>
    /// <param name="apiVersion">客户端类型名（VersionEnum 名，如 Pc）</param>
    /// <returns></returns>
    Task<List<string>> GetAuthCodeAsync(long userId, string apiVersion);


    /// <summary>
    /// 获取权限urls（按角色端范围过滤，过滤规则同 GetAuthCodeAsync）
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="apiVersion">客户端类型名（VersionEnum 名，如 Pc）</param>
    /// <returns></returns>
    Task<List<UrlAccessControlVo>> GetUrlAccessControlAsync(long userId, string apiVersion);
}
