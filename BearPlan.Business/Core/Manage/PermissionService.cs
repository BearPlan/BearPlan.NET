using BearPlan.Common.Enums;
using BearPlan.Core.Attributes;
using BearPlan.Core.Enums;
using BearPlan.Core.Extensions;
using BearPlan.Core.Global;
using BearPlan.Core.Model;
using BearPlan.Entity.Core.Permission;
using BearPlan.Entity.Core.Permission.Role;
using BearPlan.Entity.Core.Permission.User;
using BearPlan.Entity.Core.System;
using BearPlan.Models.Auth;
using BearPlan.Common.Global;

namespace BearPlan.Business.Core.Permission;

/// <summary>
/// 权限服务
/// </summary>
public class PermissionService : BaseServices<Role>, IPermissionService
{
    #region 基础方法

    /// <summary>
    /// 获取权限标识符
    /// </summary>
    /// <param name="userId">用户Id</param>
    /// <param name="apiVersion">客户端类型名（VersionEnum 名，如 Pc），参与端范围过滤与缓存 key 区分</param>
    /// <returns></returns>
    [UseCache(Expiration = 60, KeyPrefix = GlobalConstants.CachePrefix.UserAuthCodes)]
    public async Task<List<string>> GetAuthCodeAsync(long userId, string apiVersion)
    {
        var validRoleIds = await GetValidRoleIdsAsync(userId, apiVersion);
        if (validRoleIds.Count == 0)
        {
            return [];
        }

        var authCodeList = await SugarClient
            .Queryable<UserRole, RoleMenu, Menu>((ur, rm, m) => ur.RoleId == rm.RoleId && rm.MenuId == m.Id)
            .GroupBy((ur, rm, m) => m.Permission)
            .Where((ur, rm, m) => ur.UserId == userId && validRoleIds.Contains(ur.RoleId) &&
                                  m.MenuType != MenuTypeEnum.Directory && m.Permission != null)
            .OrderBy((ur, rm, m) => m.Permission)
            .ClearFilter<ICreateIdEntity>()
            .Select((ur, rm, m) => m.Permission).ToListAsync();
        authCodeList = authCodeList.Where(x => !x.IsNullOrEmpty()).ToList();
        return authCodeList;
    }


    /// <summary>
    /// 获取权限urls
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="apiVersion">客户端类型名（VersionEnum 名，如 Pc），参与端范围过滤与缓存 key 区分</param>
    /// <returns></returns>
    [UseCache(Expiration = 60, KeyPrefix = GlobalConstants.CachePrefix.UserAuthUrls)]
    public async Task<List<UrlAccessControlVo>> GetUrlAccessControlAsync(long userId, string apiVersion)
    {
        var validRoleIds = await GetValidRoleIdsAsync(userId, apiVersion);
        if (validRoleIds.Count == 0)
        {
            return [];
        }

        var urlAccessControlList = await SugarClient
            .Queryable<UserRole, RoleApis, Apis>((ur, ra, a) => ur.RoleId == ra.RoleId && ra.ApisId == a.Id)
            .GroupBy((ur, ra, a) => new { a.Url, a.Method })
            .Where(ur => ur.UserId == userId && validRoleIds.Contains(ur.RoleId))
            .OrderBy((ur, ra, a) => a.Url)
            .ClearFilter<ICreateIdEntity>()
            .Select((ur, ra, a) => new UrlAccessControlVo
            {
                Url = a.Url,
                Method = a.Method
            }).ToListAsync();
        urlAccessControlList = urlAccessControlList.Where(x => !x.IsNullOrEmpty()).ToList();
        return urlAccessControlList;
    }

    /// <summary>
    /// 查询用户在指定端生效的角色ID集合（角色权限聚合的统一收口）：
    /// 角色端范围 VersionString 为空表示全端生效（兼容存量角色）；
    /// 否则必须包含当前请求端，该角色的菜单/接口权限才计入
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="apiVersion">客户端类型名（VersionEnum 名，如 Pc），解析失败回退 Def</param>
    /// <returns></returns>
    private async Task<List<long>> GetValidRoleIdsAsync(long userId, string apiVersion)
    {
        var version = Enum.TryParse<VersionEnum>(apiVersion, out var parsed) ? parsed : VersionEnum.Def;
        var roles = await SugarClient.Queryable<UserRole, Role>((ur, r) => ur.RoleId == r.Id)
            .Where((ur, r) => ur.UserId == userId)
            .Select((ur, r) => new { RoleId = ur.RoleId, r.VersionString })
            .ToListAsync();
        return roles
            .Where(x => x.VersionString.IsNullOrEmpty() ||
                        x.VersionString.ToObject<List<VersionEnum>>().Contains(version))
            .Select(x => x.RoleId)
            .ToList();
    }

    #endregion
}
