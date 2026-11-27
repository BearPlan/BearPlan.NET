using BearPlan.Core.Entity;
using SqlSugar;

namespace BearPlan.Entity.Core.System;

/// <summary>
/// 短信发送记录
/// </summary>
[SugarTable("sys_sms", IsDisabledDelete = true)]
public class Sms : BaseEntity<long>
{
    /// <summary>
    /// 手机号
    /// </summary>
    [SugarColumn(Length = 11)]
    public string Phone { get; set; } = string.Empty;

    /// <summary>
    /// 短信内容（验证码 JSON 等模板参数）
    /// </summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>
    /// 短信模板编号
    /// </summary>
    public string TemplateId { get; set; } = string.Empty;

    /// <summary>
    /// 短信服务商
    /// </summary>
    public string SmsOperator { get; set; } = string.Empty;

    /// <summary>
    /// 是否发送成功
    /// </summary>
    public bool IsSuccess { get; set; }
}
