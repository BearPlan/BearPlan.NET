using System.Collections.Generic;
using BearPlan.Common.Enums;
using BearPlan.Core.Enums;
using BearPlan.Core.Entity;
using BearPlan.Core.Extensions;
using BearPlan.Entity.Core.Permission.User;
using BearPlan.Entity.Core.Permission;
using BearPlan.Entity.Core.System;
using SqlSugar;

namespace BearPlan.Entity.Core.Permission.Role
{
    /// <summary>
    /// 角色
    /// </summary>
    [SugarTable("sys_role", IsDisabledDelete = true)]
    [SugarIndex("unique_{table}_Name", nameof(Name), OrderByType.Asc, true)]
    [SugarIndex("unique_{table}_AuthCode", nameof(AuthCode), OrderByType.Asc, true)]
    public class Role : BaseEntity<long>
    {
        /// <summary>
        /// 角色名称
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// 角色等级
        /// </summary>
        public int Level { get; set; }

        /// <summary>
        /// 描述
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// 数据权限
        /// </summary>
        public DataScopeType DataScopeType { get; set; }

        /// <summary>
        /// 角色代码
        /// </summary>
        public string AuthCode { get; set; } = string.Empty;

        /// <summary>
        /// 权限作用范围（端集合 JSON 数组字符串，如 [1,2]；落库真身，请求绑定以此字段为准）。
        /// 可空：null/空串表示全端生效（见 PermissionService 过滤逻辑），且前端提交不带 versions 时 DTO 会回写 null
        /// </summary>
        public string VersionString { get; set; }

        /// <summary>
        /// 权限作用范围端集合（与 <see cref="VersionString"/> 双向映射，不落库；空集合表示未配置）。
        /// 注意：Newtonsoft 反序列化对 getter 返回实例的 List 属性走「填充」语义不调 setter，
        /// 请求侧 versions 数组不会回写 <see cref="VersionString"/>，由前端提交时同步该字符串
        /// </summary>
        [SugarColumn(IsIgnore = true)]
        public List<VersionEnum> Versions
        {
            get { return VersionString?.ToObject<List<VersionEnum>>() ?? []; }
            set { VersionString = value.ToJson(); }
        }

        /// <summary>
        /// 菜单集合
        /// </summary>
        [SugarColumn(IsIgnore = true)]
        [Navigate(typeof(RoleMenu), nameof(RoleMenu.RoleId), nameof(RoleMenu.MenuId))]
        public List<Menu> Menus { get; set; }

        /// <summary>
        /// 部门集合
        /// </summary>
        [SugarColumn(IsIgnore = true)]
        [Navigate(typeof(RoleDept), nameof(RoleDept.RoleId), nameof(RoleDept.DeptId))]
        public List<Dept> Depts { get; set; }

        /// <summary>
        /// 用户列表
        /// </summary>
        [SugarColumn(IsIgnore = true)]
        [Navigate(typeof(UserRole), nameof(UserRole.RoleId), nameof(UserRole.UserId))]
        public List<User.User> Users { get; set; }


        /// <summary>
        /// 菜单集合
        /// </summary>
        [SugarColumn(IsIgnore = true)]
        [Navigate(typeof(RoleApis), nameof(RoleApis.RoleId), nameof(RoleApis.ApisId))]
        public List<Apis> Apis { get; set; }
    }
}
