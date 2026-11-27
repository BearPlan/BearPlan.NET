using System.ComponentModel.DataAnnotations;

namespace BearPlan.Common.Enums;

/// <summary>
/// 应用/插件版本状态（插件版本在此之上承载审批流：草稿 → 待审核 → 审核通过 → 已发布）
/// </summary>
public enum VersionStatusEnum
{
    /// <summary>
    /// 已弃用（不再推荐使用，已发布版本的下线状态）
    /// </summary>
    [Display(Name = "已弃用")]
    Deprecated = -1,
    /// <summary>
    /// 草稿（未发布，作者仍可编辑）
    /// </summary>
    [Display(Name = "草稿")]
    Draft = 0,

    /// <summary>
    /// 开发者预览（仅特定渠道可见，不对外发布）
    /// </summary>
    [Display(Name = "开发者预览")]
    Developer = 1,

    /// <summary>
    /// 已发布（对外可见，允许下载/更新）
    /// </summary>
    [Display(Name = "已发布")]
    Published = 2,

    /// <summary>
    /// 待审核（插件版本提交审核后等待管理员审批；仅插件版本使用）
    /// </summary>
    [Display(Name = "待审核")]
    PendingReview = 3,

    /// <summary>
    /// 已驳回（审核未通过，作者修改后可重新提交；仅插件版本使用）
    /// </summary>
    [Display(Name = "已驳回")]
    Rejected = 4,

    /// <summary>
    /// 审核通过（待发布；仅插件版本使用）
    /// </summary>
    [Display(Name = "审核通过")]
    Approved = 5,
}
