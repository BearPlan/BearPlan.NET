using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using BearPlan.Core.Pager;
using BearPlan.Entity.Core.System;
using BearPlan.Models;

namespace BearPlan.IBusiness.Core.System;

/// <summary>
/// 文件记录接口
/// </summary>
public interface IFileRecordService : IBaseServices<FileRecord>
{
    #region CRUD
    /// <summary>
    /// 分页查询
    /// </summary>
    Task<PagedResults<FileRecordDTO>> GetPageAsync(FileRecordParam param);

    /// <summary>
    /// 查询详情
    /// </summary>
    Task<FileRecordInfo> GetInfoAsync(long id);

    /// <summary>
    /// 新增
    /// </summary>
    Task<long> AddAsync(UpdateFileRecordParam param);

    /// <summary>
    /// 编辑
    /// </summary>
    Task<long> UpdateAsync(UpdateFileRecordParam param);

    /// <summary>
    /// 删除
    /// </summary>
    Task<int> DeleteAsync(HashSet<long> ids);
    #endregion
    #region 扩展
    /// <summary>
    /// 上传文件（内容 MD5 查重命中直接复用已有 id，IFormFile 解析在控制器层完成）
    /// </summary>
    /// <param name="entity">已解析的文件记录（Id、FilePath 由存储层回填；Md5 为空时跳过查重）</param>
    /// <param name="stream">文件内容流</param>
    Task<long> UploadAsync(FileRecord entity, Stream stream);
    #endregion
}
