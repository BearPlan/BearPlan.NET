using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using BearPlan.Core.Helper;
using BearPlan.Core.IdGenerator;
using BearPlan.Core.Pager;
using BearPlan.Core;
using BearPlan.Entity.Core.System;
using BearPlan.IBusiness;
using BearPlan.Models;
using SqlSugar;

namespace BearPlan.Business.Core.System;

/// <summary>
/// 文件记录服务
/// </summary>
public class FileRecordService : BaseServices<FileRecord>, IFileRecordService
{
    #region CRUD
    /// <summary>
    /// 分页查询
    /// </summary>
    public async Task<PagedResults<FileRecordDTO>> GetPageAsync(FileRecordParam param)
    {
        var page = await GetIQueryable().Select(x => new FileRecordDTO
        {
        }, true).SearchWhere(param).ToPagedResultsAsync(param);
        return page;
    }

    /// <summary>
    /// 查询详情
    /// </summary>
    public async Task<FileRecordInfo> GetInfoAsync(long id)
    {
        var entity = await GetIQueryable(x => x.Id == id).Select<FileRecordInfo>().FirstAsync();
        return entity;
    }

    /// <summary>
    /// 新增
    /// </summary>
    public async Task<long> AddAsync(UpdateFileRecordParam param)
    {
        var model = App.Mapper.MapTo<FileRecord>(param);
        await AddAsync(model);
        return model.Id;
    }

    /// <summary>
    /// 编辑
    /// </summary>
    public async Task<long> UpdateAsync(UpdateFileRecordParam param)
    {
        var model = App.Mapper.MapTo<FileRecord>(param);
        await UpdateAsync(model);
        return param.Id;
    }

    /// <summary>
    /// 删除
    /// </summary>
    public async Task<int> DeleteAsync(HashSet<long> ids)
    {
        var fileList = await GetIQueryable(x => ids.Contains(x.Id)).ToListAsync();
        var result = await DeleteAsync(x => ids.Contains(x.Id));
        var webRootPath = App.WebHostEnvironment.WebRootPath;
        foreach (var file in fileList)
        {
            // FilePath 存的是相对访问路径，拼接站点根目录转绝对路径后再删（历史数据同样生效）
            string absolutePath = Path.Combine(webRootPath, file.FilePath.TrimStart('/'));
            FileHelper.Delete(absolutePath);
            // 目录名与记录 id 相同（uploads/file/{id}/ 新结构）时整个目录一并清理；历史目录结构只删单个文件
            string directory = Path.GetDirectoryName(absolutePath);
            if (!string.IsNullOrEmpty(directory) && Path.GetFileName(directory) == file.Id.ToString())
            {
                try
                {
                    Directory.Delete(directory, true);
                }
                catch
                {
                    // ignored
                }
            }
        }
        return result;
    }
    #endregion
    #region 扩展
    /// <summary>
    /// 上传文件（查重 + 存储：写盘 + 落库，IFormFile 解析在控制器层完成）
    /// </summary>
    /// <param name="entity">已解析的文件记录（Id、FilePath 由本方法回填；Md5 为空时跳过查重）</param>
    /// <param name="stream">文件内容流</param>
    public async Task<long> UploadAsync(FileRecord entity, Stream stream)
    {
        // 内容 MD5 命中已有记录（秒传）：直接返回已有 id，不写盘、不落库
        if (!string.IsNullOrEmpty(entity.Md5))
        {
            var existing = await GetIQueryable(x => x.Md5 == entity.Md5).FirstAsync();
            if (existing != null)
            {
                return existing.Id;
            }
        }

        // 落盘前先生成记录 id：存储目录按 id 隔离（wwwroot/uploads/file/{id}/），目录内保留解析好的文件名
        long id = IdHelper.NextId();

        string recordDir = Path.Combine(App.WebHostEnvironment.WebRootPath, "uploads", "file", id.ToString());
        if (!Directory.Exists(recordDir))
        {
            Directory.CreateDirectory(recordDir);
        }

        string absolutePath = Path.Combine(recordDir, entity.NewName);
        await using (var fs = new FileStream(absolutePath, FileMode.CreateNew))
        {
            await stream.CopyToAsync(fs);
            fs.Flush();
        }

        // 存相对访问路径（/uploads/file/{id}/{fileName}），可直接作为静态资源 URL
        entity.Id = id;
        entity.FilePath = "/" + Path.GetRelativePath(App.WebHostEnvironment.WebRootPath, absolutePath)
            .Replace("\\", "/");

        await AddAsync(entity);
        return entity.Id;
    }
    #endregion
}
