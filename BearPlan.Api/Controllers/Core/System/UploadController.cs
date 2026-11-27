using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Asp.Versioning;
using BearPlan.Api.Controllers.Common;
using BearPlan.Common.Enums;
using BearPlan.Core;
using BearPlan.Core.Attributes;
using BearPlan.Core.Exception;
using BearPlan.IBusiness;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BearPlan.Api.Controllers.Core.System;

/// <summary>
/// 上传管理
/// </summary>
[Route("/api/[controller]/[action]")]
public class UploadController(IUserService userService) : BaseApiController
{
    private readonly IUserService _userService = userService ?? throw new ArgumentNullException(nameof(userService));

    /// <summary>
    /// 上传当前用户头像
    /// </summary>
    /// <remarks>
    /// 仅支持 jpg / jpeg / png / gif，单文件最大 5MB；
    /// 文件保存到 wwwroot/uploads/avatar/{yyyyMMdd}/ 下，
    /// 成功后把 URL 写入当前用户 Avatar 字段，并返回可直接访问的 URL 路径。
    /// </remarks>
    /// <param name="avatar">头像文件</param>
    /// <returns>头像访问 URL（如 /uploads/avatar/20260805/xxx.png）</returns>
    [HttpPost]
    [Online]
    [ApiVersion("1.0", Deprecated = false)]
    public async Task<string> AvatarAsync(IFormFile avatar)
    {
        if (avatar == null || avatar.Length == 0)
        {
            throw new BusException("未选择文件");
        }

        // 校验扩展名：与前端头像场景保持一致的图片白名单
        string[] allowedExtensions = [".jpg", ".jpeg", ".png", ".gif"];
        string extension = Path.GetExtension(avatar.FileName).ToLower();
        if (!allowedExtensions.Contains(extension))
        {
            throw new BusException($"文件 {avatar.FileName} 格式有误，仅支持 {string.Join("、", allowedExtensions)} 格式");
        }

        // 校验大小：头像无需大图，5MB 上限足够覆盖高清原图
        const long maxAvatarSize = 5 * 1024 * 1024;
        if (avatar.Length > maxAvatarSize)
        {
            throw new BusException($"文件 {avatar.FileName} 大小超过限制（5MB）");
        }

        // 存储目录：wwwroot/uploads/avatar/{yyyyMMdd}/，按天分目录便于清理与排查
        string relativeDir = Path.Combine("uploads", "avatar", DateTime.Now.ToString("yyyyMMdd"));
        string absoluteDir = Path.Combine(App.WebHostEnvironment.WebRootPath, relativeDir);
        if (!Directory.Exists(absoluteDir))
        {
            Directory.CreateDirectory(absoluteDir);
        }

        // 文件名：时间戳 + 扩展名，保证唯一且可追溯（仿参考 UploadController 风格）
        string fileName = DateTimeOffset.Now.ToUnixTimeSeconds().ToString() + extension;
        string absolutePath = Path.Combine(absoluteDir, fileName);
        string relativeUrl = "/" + Path.Combine(relativeDir, fileName).Replace("\\", "/");

        // 保存文件
        using (var fs = new FileStream(absolutePath, FileMode.CreateNew))
        {
            await avatar.CopyToAsync(fs);
        }

        // 文件落盘成功后，把 URL 写入当前用户 Avatar 字段（含旧文件清理与缓存失效）
        await _userService.UpdateAvatarAsync(relativeUrl);
        return relativeUrl;
    }
}
