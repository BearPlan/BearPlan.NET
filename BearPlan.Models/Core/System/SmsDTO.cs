using BearPlan.Core.Attributes;
using BearPlan.Core.Pager;
using BearPlan.Entity.Core.System;
using BearPlan.Models.Common;

namespace BearPlatform.Models
{
/// <summary>
/// 短信
/// </summary>
    #region 查询参数
public class SmsParam : PageParam
    {

    }
    #endregion

    #region DTO
    /// <summary>
    ///  分页
    /// </summary>
    [AutoMapping(typeof(SmsDTO), typeof(Sms))]
    public class SmsDTO : RootKeyDTO<long>
    {
        /// <summary>
        /// 手机号
        /// </summary>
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

    /// <summary>
    /// 详情
    /// </summary>
    [AutoMapping(typeof(SmsInfo), typeof(Sms))]
    public class SmsInfo : Sms
    {

    }
    /// <summary>
    /// 更新
    /// </summary>
    [AutoMapping(typeof(UpdateSmsParam), typeof(Sms))]
    public class UpdateSmsParam : Sms
    {
    }

    #endregion


}
