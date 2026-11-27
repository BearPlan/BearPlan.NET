namespace BearPlan.Common.Enums;

/// <summary>
/// 客户端更新类型（按版本号跨度判定，决定客户端下载方式与启动拦截策略）
/// </summary>
public enum UpdateTypeEnum
{
    /// <summary>
    /// 未判定（CheckUpdate 之外的返回场景不适用更新类型）
    /// </summary>
    None = 0,

    /// <summary>
    /// 普通更新：仅修订号变更，可跳过，下载增量包
    /// </summary>
    Normal = 1,

    /// <summary>
    /// 强制更新：次版本变更，拦截启动，下载增量包
    /// </summary>
    Force = 2,

    /// <summary>
    /// 完整包重装：主版本变更，拦截启动，放弃增量包重新下载完整安装包（如 Windows exe）
    /// </summary>
    FullPackage = 3,
}
