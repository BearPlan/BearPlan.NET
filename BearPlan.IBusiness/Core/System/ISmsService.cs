using System.Threading.Tasks;
using BearPlan.Core.Pager;
using BearPlan.Entity.Core.System;
using BearPlan.IBusiness;
using BearPlatform.Models;

namespace BearPlan.IBusiness.Core.System;

/// <summary>
/// 短信服务
/// </summary>
public interface ISmsService : IBaseServices<Sms>
{
    #region 基础接口

    /// <summary>
    /// 分页
    /// </summary>
    /// <param name="param"></param>
    /// <returns></returns>
    Task<PagedResults<SmsDTO>> GetPageAsync(SmsParam param);
    /// <summary>
    /// 详情
    /// </summary>
    /// <param name="id"></param>
    /// <returns></returns>
    Task<SmsInfo> GetInfoAsync(long id);
    /// <summary>
    /// 创建
    /// </summary>
    /// <param name="param"></param>
    /// <returns></returns>
    Task<long> AddAsync(UpdateSmsParam param);

    /// <summary>
    /// 更新
    /// </summary>
    /// <param name="param"></param>
    /// <returns></returns>
    Task<long> UpdateAsync(UpdateSmsParam param);

    /// <summary>
    /// 删除
    /// </summary>
    /// <param name="ids"></param>
    /// <returns></returns>
    Task<int> DeleteAsync(HashSet<long> ids);

    #endregion

    /// <summary>
    /// 发送短信验证码：先校验图形验证码，再校验手机号、防重发、生成 6 位验证码并落缓存；按配置决定真实发送或返回固定码
    /// </summary>
    /// <param name="mobile">手机号</param>
    /// <param name="captcha">图形验证码（由 CaptchaAsync 生成，必填）</param>
    /// <param name="captchaId">图形验证码会话 Id（由 CaptchaAsync 返回，必填）</param>
    /// <returns>是否处理成功（失败会抛 BusException）</returns>
    Task<bool> SendVerificationCodeAsync(string mobile, string captcha, string captchaId);

}
