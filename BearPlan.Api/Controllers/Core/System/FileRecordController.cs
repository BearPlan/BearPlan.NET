using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Asp.Versioning;
using BearPlan.Api.Controllers.Common;
using BearPlan.Core;
using BearPlan.Core.Exception;
using BearPlan.Core.Helper;
using BearPlan.Core.Pager;
using BearPlan.Entity.Core.System;
using BearPlan.IBusiness;
using BearPlan.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BearPlan.Api.Controllers.Core.System;

/// <summary>
/// 文件记录管理
/// </summary>
[Route("/api/[controller]/[action]")]
public class FileRecordController(IFileRecordService service) : BaseApiController
{
    private readonly IFileRecordService _service = service ?? throw new ArgumentNullException(nameof(service));
    #region CRUD
    /// <summary>
    /// 分页查询
    /// </summary>
    [HttpGet]
    [ApiVersion("1.0", Deprecated = false)]
    public async Task<PagedResults<FileRecordDTO>> GetPageAsync([FromQuery] FileRecordParam param) =>
        await _service.GetPageAsync(param);

    /// <summary>
    /// 查询详情
    /// </summary>
    [HttpGet]
    [ApiVersion("1.0", Deprecated = false)]
    public async Task<FileRecordInfo> GetInfoAsync(long id) =>
        await _service.GetInfoAsync(id);

    /// <summary>
    /// 新增
    /// </summary>
    [HttpPost]
    [ApiVersion("1.0", Deprecated = false)]
    public async Task<long> AddAsync(UpdateFileRecordParam param) => await _service.AddAsync(param);

    /// <summary>
    /// 编辑
    /// </summary>
    [HttpPut]
    [ApiVersion("1.0", Deprecated = false)]
    public async Task<long> UpdateAsync(UpdateFileRecordParam param) => await _service.UpdateAsync(param);

    /// <summary>
    /// 删除
    /// </summary>
    [HttpDelete]
    [ApiVersion("1.0", Deprecated = false)]
    public async Task<int> Delete([FromBody] HashSet<long> ids) => await _service.DeleteAsync(ids);
    #endregion
    #region 扩展
    /// <summary>
    /// 上传文件
    /// </summary>
    /// <param name="file">文件</param>
    /// <param name="scene">业务场景（如 avatar / goods / banner 等，用于追溯具体业务来源）</param>
    [HttpPost]
    [ApiVersion("1.0", Deprecated = false)]
    public async Task<long> UploadAsync(IFormFile file, [FromForm] string scene)
    {
        if (file == null || file.Length == 0)
        {
            throw new BusException("未选择文件");
        }

        // 解析 IFormFile：按扩展名归类文件类型，清理非法字符；存储由服务层完成
        var fileExtensionName = FileHelper.GetExtensionName(file.FileName);
        var fileTypeName = FileHelper.GetFileTypeName(fileExtensionName);
        var fileTypeNameEn = FileHelper.GetFileTypeNameEn(fileTypeName);

        // 目录已按记录 id 隔离，不会重名冲突；空文件名兜底为时间戳 + 扩展名
        string fileName = Path.GetFileName(file.FileName);
        foreach (var c in Path.GetInvalidFileNameChars())
        {
            fileName = fileName.Replace(c, '_');
        }
        if (string.IsNullOrEmpty(fileName))
        {
            fileName = DateTimeOffset.Now.ToUnixTimeSeconds() + fileExtensionName;
        }

        var entity = new FileRecord
        {
            Description = file.FileName,
            OriginalName = file.FileName,
            NewName = fileName,
            Size = FileHelper.GetFileSize(file.Length),
            ContentType = file.ContentType,
            ContentTypeName = fileTypeName,
            ContentTypeNameEn = fileTypeNameEn,
            Scene = scene
        };

        await using (var stream = file.OpenReadStream())
        {
            // 计算文件内容 MD5（小写 32 位），服务层按哈希查重：命中直接复用已有记录，不重复存储
            using (var md5 = MD5.Create())
            {
                entity.Md5 = Convert.ToHexString(await md5.ComputeHashAsync(stream)).ToLowerInvariant();
            }
            stream.Position = 0;

            return await _service.UploadAsync(entity, stream);
        }
    }

    /// <summary>
    /// 读取文件流
    /// </summary>
    /// <param name="id">文件记录 id</param>
    /// <returns>文件数据流，图片可在浏览器内联预览</returns>
    // 相对模板 {id} 与类级 /api/[controller]/[action] 组合，最终路由 /api/FileRecord/Read/{id}（在 /api 体系下可走代理）；AllowAnonymous 免 token 内联打开图片
    [HttpGet("{id}")]
    [ApiVersion("0", Deprecated = false)]
    [AllowAnonymous]
    [ApiExplorerSettings(IgnoreApi = true)]
    public async Task<IActionResult> ReadAsync(long id)
    {
        var info = await _service.GetInfoAsync(id);
        if (info == null)
        {
            throw new BusException("文件不存在");
        }

        // FilePath 存相对访问路径，拼接站点根目录转绝对路径后打开只读流
        string absolutePath = Path.Combine(App.WebHostEnvironment.WebRootPath, info.FilePath.TrimStart('/'));
        if (!Path.Exists(absolutePath))
        {
            throw new BusException("文件不存在或已删除");
        }

        // 不带文件名的 File 重载：不设附件下载头，图片等浏览器可直接内联渲染
        var stream = new FileStream(absolutePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return File(stream, string.IsNullOrEmpty(info.ContentType) ? "application/octet-stream" : info.ContentType);
    }
    #endregion
}
