using BearPlan.Core.Entity;
using SqlSugar;

namespace BearPlan.Entity.Core.System
{
    /// <summary>
    /// 文件记录
    /// </summary>
    [SugarTable("sys_file_record", IsDisabledDelete = true)]
    public class FileRecord : BaseEntity<long>
    {
        /// <summary>
        /// 文件描述
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// 文件类型
        /// </summary>
        public string ContentType { get; set; }

        /// <summary>
        /// 文件类别
        /// </summary>
        public string ContentTypeName { get; set; }

        /// <summary>
        /// 文件类别英文名称
        /// </summary>
        public string ContentTypeNameEn { get; set; }

        /// <summary>
        /// 文件原名称
        /// </summary>
        public string OriginalName { get; set; }

        /// <summary>
        /// 文件新名称
        /// </summary>
        public string NewName { get; set; }

        /// <summary>
        /// 文件存储路径
        /// </summary>
        public string FilePath { get; set; }

        /// <summary>
        /// 文件大小
        /// </summary>
        public string Size { get; set; }

        /// <summary>
        /// 业务场景（上传时携带，用于追溯具体业务来源）
        /// </summary>
        [SugarColumn(IsNullable = true, Length = 50)]
        public string Scene { get; set; } = string.Empty;

        /// <summary>
        /// 文件内容 MD5（小写 32 位；上传查重用，同一文件只存一份）
        /// </summary>
        [SugarColumn(IsNullable = true, Length = 32)]
        public string Md5 { get; set; } = string.Empty;
    }
}
