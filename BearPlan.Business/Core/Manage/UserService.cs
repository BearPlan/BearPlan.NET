using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BearPlan.Common.Enums;
using BearPlan.Common.Global;
using BearPlan.Common.MultiLanguage.Resources;
using BearPlan.Core;
using BearPlan.Core.Attributes;
using BearPlan.Core.ConfigOptions;
using BearPlan.Core.Enums;
using BearPlan.Core.Exception;
using BearPlan.Core.Extensions;
using BearPlan.Core.Global;
using BearPlan.Core.Helper;
using BearPlan.Core.IdGenerator;
using BearPlan.Core.Pager;
using BearPlan.Core.Utils;
using BearPlan.Entity.Core.Permission.User;
using BearPlan.IBusiness;
using BearPlan.Models;
using SixLabors.ImageSharp.Processing.Processors.Quantization;
using SqlSugar;

namespace BearPlan.Business.Core.Permission;

/// <summary>
/// 用户服务
/// </summary>
public class UserService : BaseServices<User>, IUserService
{
    #region 字段
    private readonly IDeptService _deptService;
    private readonly IRoleService _roleService;

    /// <summary>个性签名最大长度，与 User.Signature 列长保持一致</summary>
    private const int SignatureMaxLength = 200;

    /// <summary>手机号最大长度，与 User.Phone 列长保持一致</summary>
    private const int PhoneMaxLength = 11;
    #endregion

    #region 构造函数
    public UserService(IDeptService deptService, IRoleService roleService)
    {
        _deptService = deptService;
        _roleService = roleService;
    }
    #endregion

    #region CRUD
    /// <summary>
    /// 分页查询
    /// </summary>
    public async Task<PagedResults<UserDTO>> GetPageAsync(UserParam param)
    {
        var page = await GetIQueryable().WhereIF(param.DeptId!=null,x=>x.DeptId==param.DeptId).Select(x => new UserDTO
        {
        }, true).SearchWhere(param).ToPagedResultsAsync(param);
        return page;
    }

    /// <summary>
    /// 查询详情
    /// </summary>
    //[UseCache(Expiration = 60, KeyPrefix = GlobalConstants.CachePrefix.UserInfoById)]
    public async Task<UserInfo> GetInfoAsync(long id)
    {
        // isClearCreateIdFilter:true 清除创建人数据权限过滤——按 id 查指定用户（登录/鉴权场景），
        // 不应受当前操作者的数据权限限制（否则他人/自注册用户会因 create_id 不匹配而查不到 → 401）
        var entity = await GetIQueryable(x => x.Id == id)
            .Includes(x => x.Dept)
            .Includes(x => x.Roles)
            .Includes(x => x.Jobs)
            .Select<UserInfo>(x=> new UserInfo
            {
                Dept = x.Dept,
                Roles = x.Roles,
                Jobs   = x.Jobs
            }

            ,true).FirstAsync();
        return entity;
    }

    /// <summary>
    /// 新增
    /// </summary>
    [UseTran]
    public async Task<long> AddAsync(UpdateUserParam param)
    {
        if (await GetIQueryable(x => x.UserName == param.UserName).AnyAsync())
        {
            throw new BusException(ValidationError.IsExist(param, nameof(param.UserName)));
        }

        //if (!string.IsNullOrEmpty(param.Email) &&
        //    await GetIQueryable(x => x.Email == param.Email).AnyAsync())
        //{
        //    throw new BusException(ValidationError.IsExist(param, nameof(param.Email)));
        //}

        //if (!string.IsNullOrEmpty(param.Phone) &&
        //    await GetIQueryable(x => x.Phone == param.Phone).AnyAsync())
        //{
        //    throw new BusException(ValidationError.IsExist(param, nameof(param.Phone)));
        //}

        var user = App.Mapper.MapTo<User>(param);

        // 设置用户默认密码
        user.Password = BCryptHelper.Hash(App.GetOptions<SystemOptions>().UserDefaultPassword);

        await AddAsync(user);

        // 用户角色关联
        if (param.RoleIds != null && param.RoleIds.Count > 0)
        {
            await SugarClient.Deleteable<UserRole>().Where(x => x.UserId == user.Id).ExecuteCommandAsync();
            var userRoles = param.RoleIds.Select(x => new UserRole { UserId = user.Id, RoleId = x }).ToList();
            await SugarClient.Insertable(userRoles).ExecuteCommandAsync();
        }

        // 用户岗位关联
        if (param.JobIds != null && param.JobIds.Count > 0)
        {
            await SugarClient.Deleteable<UserJob>().Where(x => x.UserId == user.Id).ExecuteCommandAsync();
            var userJobs = param.JobIds.Select(x => new UserJob { UserId = user.Id, JobId = x }).ToList();
            await SugarClient.Insertable(userJobs).ExecuteCommandAsync();
        }

        return user.Id;
    }

    /// <summary>
    /// 编辑
    /// </summary>
    [UseTran]
    public async Task<long> UpdateAsync(UpdateUserParam param)
    {
        var oldUser = await GetIQueryable(x => x.Id == param.Id)
            .Includes(x => x.Roles).FirstAsync();
        if (oldUser == null)
        {
            throw new BusException(ValidationError.NotExist());
        }

        if (oldUser.UserName != param.UserName &&
            await GetIQueryable(x => x.UserName == param.UserName).AnyAsync())
        {
            throw new BusException(ValidationError.IsExist(param, nameof(param.UserName)));
        }

        if (oldUser.Email != param.Email &&
            !string.IsNullOrEmpty(param.Email) &&
            await GetIQueryable(x => x.Email == param.Email).AnyAsync())
        {
            throw new BusException(ValidationError.IsExist(param, nameof(param.Email)));
        }

        if (oldUser.Phone != param.Phone &&
            !string.IsNullOrEmpty(param.Phone) &&
            await GetIQueryable(x => x.Phone == param.Phone).AnyAsync())
        {
            throw new BusException(ValidationError.IsExist(param, nameof(param.Phone)));
        }

        // 验证角色等级
        if (oldUser.Roles != null && oldUser.Roles.Count > 0)
        {
            var levels = oldUser.Roles.Select(x => x.Level);
            await _roleService.VerificationUserRoleLevelAsync(levels.Min());
        }

        var user = App.Mapper.MapTo<User>(param);
        // 更新时排除 Password, Avatar, PasswordReSetTime
        await UpdateAsync(user, null, x => new { x.Password, x.PasswordReSetTime }, false);

        // 用户角色关联
        await SugarClient.Deleteable<UserRole>().Where(x => x.UserId == user.Id).ExecuteCommandAsync();
        if (param.RoleIds != null && param.RoleIds.Count > 0)
        {
            var userRoles = param.RoleIds.Select(x => new UserRole { UserId = user.Id, RoleId = x }).ToList();
            await SugarClient.Insertable(userRoles).ExecuteCommandAsync();
        }

        // 用户岗位关联
        await SugarClient.Deleteable<UserJob>().Where(x => x.UserId == user.Id).ExecuteCommandAsync();
        if (param.JobIds != null && param.JobIds.Count > 0)
        {
            var userJobs = param.JobIds.Select(x => new UserJob { UserId = user.Id, JobId = x }).ToList();
            await SugarClient.Insertable(userJobs).ExecuteCommandAsync();
        }

        // 清理缓存
        await ClearUserCache(user.Id);
        return param.Id;
    }

    /// <summary>
    /// 删除
    /// </summary>
    public async Task<int> DeleteAsync(HashSet<long> ids)
    {
        if (ids.Contains(App.HttpUser.Id))
        {
            throw new BusException(Language.Error_ForbidToDeleteYourself);
        }

        // 验证角色等级
        await _roleService.VerificationUserRoleLevelAsync(
            await _roleService.QueryUserRoleLevelAsync(ids));

        var users = await GetIQueryable(x => ids.Contains(x.Id)).ToListAsync();
        foreach (var user in users)
        {
            await ClearUserCache(user.Id);
        }

        return await DeleteAsync(x => ids.Contains(x.Id));
    }
    #endregion

    #region 扩展

    /// <summary>
    /// 查找用户
    /// </summary>
    public async Task<UserInfo> QueryByNameAsync(string userName)
    {
        if (userName.IsEmail())
        {
            return await GetIQueryable(s => s.Email == userName)
                .Select<UserInfo>().FirstAsync();
        }

        return await GetIQueryable(s => s.UserName == userName)
            .Select<UserInfo>().FirstAsync();
    }

    /// <summary>
    /// <summary>
    /// 按用户名查找用户（手机号登录时手机号即用户名）
    /// 复用 GetInfoAsync 加载完整导航属性（Dept/Roles/Jobs），避免 LoginResult 中 user.Roles 为 null 抛 NRE
    /// </summary>
    public async Task<UserInfo> QueryByUserNameAsync(string userName)
    {
        // 清除创建人过滤：登录场景按用户名查用户，此时无登录态，filter 不应介入
        var userId = await GetIQueryable(s => s.UserName == userName).Select(s => s.Id).FirstAsync();
        if (userId == 0)
        {
            return null;
        }

        return await GetInfoAsync(userId);
    }

    /// <summary>
    /// 根据部门ID查找用户
    /// </summary>
    public async Task<List<UserDTO>> QueryByDeptIdsAsync(List<long> deptIds)
    {
        return await GetIQueryable(u => deptIds.Contains(u.DeptId))
            .Select<UserDTO>().ToListAsync();
    }

    /// <summary>
    /// 更新用户公共信息
    /// </summary>
    public async Task UpdateCenterAsync(UpdateUserCenterParam param)
    {
        // 清除创建人过滤：查当前登录用户自身，不应受数据权限限制（否则 create_id 不匹配会查不到 → "数据不存在"）
        var user = await GetIQueryable(x => x.Id == App.HttpUser.Id).FirstAsync();
        if (user == null)
        {
            throw new BusException(ValidationError.NotExist());
        }

        // 清除创建人过滤：查重需扫全部用户，否则带 filter 会漏判已被他人占用的手机号
        var checkUser = await GetIQueryable(x =>
            x.Phone == param.Phone && x.Id != App.HttpUser.Id).FirstAsync();
        if (checkUser != null)
        {
            throw new BusException(ValidationError.IsExist(param, nameof(param.Phone)));
        }

        // 签名与手机号长度校验，与 UpdateMyInfoAsync 口径一致
        if (!string.IsNullOrEmpty(param.Signature) && param.Signature.Length > SignatureMaxLength)
        {
            throw new BusException(App.L.R("Arg0_stringmax_Arg1",
                App.L.R("User_Signature"), SignatureMaxLength));
        }

        if (param.Phone != null && param.Phone.Length > PhoneMaxLength)
        {
            throw new BusException(App.L.R("Arg0_stringmax_Arg1",
                App.L.R("Sys_Phone"), PhoneMaxLength));
        }

        // 用户名为登录账号（手机号注册时即手机号），不允许修改
        user.NickName = param.NickName;
        user.Signature = param.Signature ?? string.Empty;
        user.Sex = param.Sex;
        user.Phone = param.Phone;
        user.Email = param.Email;
        await UpdateAsync(user, x => new { x.NickName, x.Signature, x.Sex, x.Phone, x.Email });

        // 清理用户信息缓存，保证下次 GetInfo 拿到新值
        await ClearUserCache(user.Id);
    }

    /// <summary>
    /// 修改我的密码（需验证原密码）
    /// </summary>
    public async Task UpdateMyPwdAsync(UpdateUserPassParam param)
    {
        var rsaOptions = App.GetOptions<RsaOptions>();
        var rsaHelper = new RsaHelper(rsaOptions.PrivateKey, rsaOptions.PublicKey);
        string oldPassword = rsaHelper.Decrypt(param.OldPassword);
        string newPassword = rsaHelper.Decrypt(param.NewPassword);
        string confirmPassword = rsaHelper.Decrypt(param.ConfirmPassword);

        if (oldPassword == newPassword)
        {
            throw new BusException(Language.Error_PasswordSameAsOld);
        }

        if (!newPassword.Equals(confirmPassword))
        {
            throw new BusException(Language.Error_InputsDoNotMatch);
        }

        var curUser = await GetIQueryable(x => x.Id == App.HttpUser.Id).FirstAsync();
        if (curUser == null)
        {
            throw new BusException(ValidationError.NotExist());
        }

        if (!BCryptHelper.Verify(oldPassword, curUser.Password))
        {
            throw new BusException(Language.Error_IncorrectOldPassword);
        }

        curUser.Password = BCryptHelper.Hash(newPassword);
        curUser.PasswordReSetTime = DateTime.Now;
        var num = await UpdateAsync(curUser, x => new { x.Password, x.PasswordReSetTime });
        if (num>0)
        {
            await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.UserInfoById +
                                        curUser.Id.ToString().ToMd5String16());
            // 清当前会话在线缓存，改密后强制重新登录
            await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.BuildOnlineKey(
                App.HttpUser.Id, App.HttpUser.ApiVersion, App.HttpUser.DeviceId));
        }
    }

    /// <summary>
    /// 修改用户密码（管理员操作，无须原密码）
    /// </summary>
    public async Task UpdatePwdAsync(UpdatePwdParam param)
    {
        var rsaOptions = App.GetOptions<RsaOptions>();
        var rsaHelper = new RsaHelper(rsaOptions.PrivateKey, rsaOptions.PublicKey);
        string newPassword = rsaHelper.Decrypt(param.NewPassword);
        if (string.IsNullOrEmpty(newPassword))
        {
            throw new BusException(App.L.R("Arg0_required", App.L.R("User_NewPassword")));
        }

        var user = await GetIQueryable(x => x.Id == param.Id).FirstAsync();
        if (user == null)
        {
            throw new BusException(ValidationError.NotExist());
        }

        user.Password = BCryptHelper.Hash(newPassword);
        user.PasswordReSetTime = DateTime.Now;
        var num = await UpdateAsync(user, x => new { x.Password, x.PasswordReSetTime });
        if (num > 0)
        {
            await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.UserInfoById +
                                        user.Id.ToString().ToMd5String16());
        }
    }

    /// <summary>
    /// 更新用户界面偏好配置
    /// </summary>
    public async Task UpdatePreferencesConfigAsync(UpdateUserPreferencesConfigParam param)
    {
        var curUser = await GetIQueryable(x => x.Id == App.HttpUser.Id).FirstAsync();
        if (curUser == null)
        {
            throw new BusException(ValidationError.NotExist());
        }

        curUser.PreferencesConfig = param.PreferencesConfig;
        var num = await UpdateAsync(curUser, x => x.PreferencesConfig);
        if (num>0)
        {
            await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.UserInfoById +
                                        curUser.Id.ToString().ToMd5String16());
            await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.BuildOnlineKey(
                App.HttpUser.Id, App.HttpUser.ApiVersion, App.HttpUser.DeviceId));
        }
    }

    /// <summary>
    /// 修改邮箱
    /// </summary>
    public async Task UpdateEmailAsync(UpdateUserEmailParam param)
    {
        var curUser = await GetIQueryable(x => x.Id == App.HttpUser.Id).FirstAsync();
        if (curUser == null)
        {
            throw new BusException(ValidationError.NotExist());
        }

        var rsaOptions = App.GetOptions<RsaOptions>();
        var rsaHelper = new RsaHelper(rsaOptions.PrivateKey, rsaOptions.PublicKey);
        string password = rsaHelper.Decrypt(param.Password);
        if (!BCryptHelper.Verify(password, curUser.Password))
        {
            throw new BusException(Language.Error_InvalidPassword);
        }

        var code = await App.Cache.GetAsync<string>(
            GlobalConstants.CachePrefix.EmailCaptcha + param.Email.ToMd5String16());
        if (string.IsNullOrEmpty(code) || !code.Equals(param.Code))
        {
            throw new BusException(Language.Error_InvalidVerificationCode);
        }

        curUser.Email = param.Email;
        await UpdateAsync(curUser, x => x.Email);
    }

    /// <summary>
    /// 更新用户头像
    /// </summary>
    /// <remarks>
    /// 由 Controller 负责文件校验与落盘，本方法只接收已上传文件的 URL 路径，
    /// 写入当前用户 Avatar 字段并清理旧头像物理文件。
    /// </remarks>
    /// <param name="url">头像访问 URL（如 /uploads/avatar/20260805/xxx.png）</param>
    public async Task UpdateAvatarAsync(string url)
    {
        var curUser = await GetIQueryable(x => x.Id == App.HttpUser.Id).FirstAsync();
        if (curUser == null)
        {
            throw new BusException(ValidationError.NotExist());
        }

        // 清理旧头像文件：仅删本项目上传产生的 /uploads/avatar/... 路径，避免误删外链 URL 或历史 base64 值
        TryDeleteAvatarFile(curUser.Avatar);

        curUser.Avatar = url;
        await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.UserInfoById +
                                    curUser.Id.ToString().ToMd5String16());
        await UpdateAsync(curUser, x => x.Avatar);
    }

    /// <summary>
    /// 删除旧头像物理文件（仅处理本项目上传产生的 /uploads/avatar/... 路径）
    /// </summary>
    private static void TryDeleteAvatarFile(string avatar)
    {
        if (string.IsNullOrWhiteSpace(avatar) || !avatar.StartsWith("/uploads/avatar/"))
        {
            return;
        }

        string physicalPath = Path.Combine(App.WebHostEnvironment.WebRootPath,
            avatar.TrimStart('/').Replace("/", Path.DirectorySeparatorChar.ToString()));
        if (File.Exists(physicalPath))
        {
            try
            {
                File.Delete(physicalPath);
            }
            catch
            {
                // 旧头像删除失败不应阻断主流程（例如文件被占用），忽略即可
            }
        }
    }

    /// <summary>
    /// 修改用户角色
    /// </summary>
    [UseTran]
    public async Task UpdateUserRoleAsync(UpdateUserRoleParam param)
    {
        var user = await GetIQueryable(x => x.Id == param.Id).FirstAsync();
        if (user == null)
        {
            throw new BusException(ValidationError.NotExist());
        }

        await SugarClient.Deleteable<UserRole>().Where(x => x.UserId == param.Id).ExecuteCommandAsync();
        if (param.RoleIds != null && param.RoleIds.Count > 0)
        {
            var userRoles = param.RoleIds.Select(r => new UserRole
            {
                UserId = param.Id, RoleId = r
            }).ToList();
            await SugarClient.Insertable(userRoles).ExecuteCommandAsync();
        }

        await ClearUserCache(param.Id);
    }

    /// <summary>
    /// 修改用户岗位
    /// </summary>
    [UseTran]
    public async Task UpdateUserJobAsync(UpdateUserJobParam param)
    {
        var user = await GetIQueryable(x => x.Id == param.Id).FirstAsync();
        if (user == null)
        {
            throw new BusException(ValidationError.NotExist());
        }

        await SugarClient.Deleteable<UserJob>().Where(x => x.UserId == param.Id).ExecuteCommandAsync();
        if (param.JobIds != null && param.JobIds.Count > 0)
        {
            var userJobs = param.JobIds.Select(r => new UserJob { UserId = param.Id, JobId = r }).ToList();
            await SugarClient.Insertable(userJobs).ExecuteCommandAsync();
        }

        await ClearUserCache(param.Id);
    }



    /// <summary>
    /// 动态修改我的资料（按字段名单独更新：昵称 / 个性签名 / 性别 / 邮箱 / 手机号）
    /// </summary>
    public async Task UpdateMyInfoAsync(UpdateMyInfoParam param)
    {
        var curUser = await GetIQueryable(x => x.Id == App.HttpUser.Id).FirstAsync();
        if (curUser == null)
        {
            throw new BusException(ValidationError.NotExist());
        }

        // 字段名白名单匹配（忽略大小写），未登记字段一律拒绝，避免形成任意列更新漏洞
        switch (param.Field?.Trim().ToFirstLowerStr())
        {
            case "nickname":
                if (string.IsNullOrWhiteSpace(param.Value))
                {
                    throw new BusException(App.L.R("Arg0_required", App.L.R("User_NickName")));
                }
                curUser.NickName = param.Value.Trim();
                await UpdateAsync(curUser, x => new { x.NickName });
                break;

            case "signature":
                if (param.Value != null && param.Value.Length > SignatureMaxLength)
                {
                    throw new BusException(App.L.R("Arg0_stringmax_Arg1",
                        App.L.R("User_Signature"), SignatureMaxLength));
                }
                curUser.Signature = param.Value?.Trim() ?? string.Empty;
                await UpdateAsync(curUser, x => new { x.Signature });
                break;

            case "sex":
                // 兼容数字串（"1"）与枚举名（"Man"）两种传值，解析失败或越界统一报格式错误
                if (!Enum.TryParse<SexEnum>(param.Value, true, out var sex) ||
                    !Enum.IsDefined(typeof(SexEnum), sex))
                {
                    throw new BusException(App.L.R("Arg0_Error_Format", App.L.R("User_Gender")));
                }
                curUser.Sex = sex;
                await UpdateAsync(curUser, x => new { x.Sex });
                break;

            case "email":
                // 查重需扫全部用户，否则会漏判已被他人占用的邮箱（与 UpdateCenterAsync 口径一致）
                if (await GetIQueryable(x => x.Email == param.Value && x.Id != App.HttpUser.Id).AnyAsync())
                {
                    throw new BusException(App.L.R("Arg0_Arg1_IsExist",
                        App.L.R("User_Email"), param.Value));
                }
                curUser.Email = param.Value;
                await UpdateAsync(curUser, x => new { x.Email });
                break;

            case "phone":
                if (param.Value != null && param.Value.Length > PhoneMaxLength)
                {
                    throw new BusException(App.L.R("Arg0_stringmax_Arg1",
                        App.L.R("Sys_Phone"), PhoneMaxLength));
                }
                // 查重需扫全部用户，否则会漏判已被他人占用的手机号（与 UpdateCenterAsync 口径一致）
                if (await GetIQueryable(x => x.Phone == param.Value && x.Id != App.HttpUser.Id).AnyAsync())
                {
                    throw new BusException(App.L.R("Arg0_Arg1_IsExist",
                        App.L.R("Sys_Phone"), param.Value));
                }
                curUser.Phone = param.Value;
                await UpdateAsync(curUser, x => new { x.Phone });
                break;

            default:
                throw new BusException(App.L.R("Error_InvalidField_Arg0", param.Field));
        }

        // 清理用户信息缓存，保证下次 GetInfo 拿到新值
        await ClearUserCache(curUser.Id);
    }
    #endregion

    #region 私有方法
    /// <summary>
    /// 清理用户缓存
    /// </summary>
    private async Task ClearUserCache(long userId)
    {
        await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.UserInfoById +
                                    userId.ToString().ToMd5String16());
        await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.UserAuthUrls +
                                    userId.ToString().ToMd5String16());
        await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.UserAuthCodes +
                                    userId.ToString().ToMd5String16());
        await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.UserMenuById +
                                    userId.ToString().ToMd5String16());
        await App.Cache.RemoveAsync(GlobalConstants.CachePrefix.UserDataScopeById +
                                    userId.ToString().ToMd5String16());
    }
    #endregion
}
