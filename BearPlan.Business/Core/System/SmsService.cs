using System;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using AlibabaCloud.OpenApiClient.Models;
using AlibabaCloud.SDK.Dysmsapi20170525.Models;
using BearPlan.Common.Global;
using BearPlan.Core;
using BearPlan.Core.Attributes;
using BearPlan.Core.ConfigOptions;
using BearPlan.Core.Exception;
using BearPlan.Core.Extensions;
using BearPlan.Core.Global;
using BearPlan.Core.Pager;
using BearPlan.Entity.Core.System;
using BearPlan.IBusiness.Core.System;
using BearPlatform.Models;
using Tea;
using RuntimeOptions = AlibabaCloud.TeaUtil.Models.RuntimeOptions;

namespace BearPlan.Business.Core.System;

/// <summary>
/// 短信服务
/// </summary>
public class SmsService : BaseServices<Sms>, ISmsService
{
    #region 构造函数
    public SmsService() : base()
    {
    }
    #endregion
    #region 基础方法
    /// <summary>
    /// 分页
    /// </summary>
    /// <param name="param"></param>
    /// <returns></returns>
    public async Task<PagedResults<SmsDTO>> GetPageAsync(SmsParam param)
    {

        var page = await GetIQueryable().Select(x => new SmsDTO
        {
        }, true).SearchWhere(param).ToPagedResultsAsync(param);
        return page;
    }

    /// <summary>
    /// 查询详情
    /// </summary>
    /// <param name="id"></param>
    /// <returns></returns>
    public async Task<SmsInfo> GetInfoAsync(long id)
    {
        var entity = await GetIQueryable(x => x.Id == id).Select<SmsInfo>().FirstAsync();
        return entity;
    }


    /// <summary>
    /// 新增
    /// </summary>
    /// <param name="param"></param>
    /// <returns></returns>
    [UseTran]
    public async Task<long> AddAsync(UpdateSmsParam param)
    {
        var model = App.Mapper.MapTo<Sms>(param);
        await AddAsync(model);
        return model.Id;
    }

    /// <summary>
    /// 编辑
    /// </summary>
    /// <param name="param"></param>
    /// <returns></returns>
    [UseTran]
    public async Task<long> UpdateAsync(UpdateSmsParam param)
    {

        var model = App.Mapper.MapTo<Sms>(param);
        await UpdateAsync(model);
        return model.Id;
    }


    /// <summary>
    /// 删除
    /// </summary>
    /// <param name="ids"></param>
    /// <returns></returns>
    [UseTran]
    public async Task<int> DeleteAsync(HashSet<long> ids)
    {
        return await LogicDeleteAsync<Sms>(x => ids.Contains(x.Id));
    }
    #endregion

    /// <summary>
    /// 未启用真实短信时使用的固定验证码，便于本地联调
    /// </summary>
    private const string FixedCode = "123457";

    /// <summary>
    /// 发送短信验证码
    /// </summary>
    /// <param name="mobile">手机号</param>
    /// <param name="captcha">图形验证码</param>
    /// <param name="captchaId">图形验证码会话 Id</param>
    /// <returns>是否处理成功</returns>
    public async Task<bool> SendVerificationCodeAsync(string mobile, string captcha, string captchaId)
    {
        // 先校验图形验证码，防止短信接口被无脑刷（图形码由 CaptchaAsync 生成，存于 login:captcha: 前缀）
        if (string.IsNullOrEmpty(captcha) || string.IsNullOrEmpty(captchaId))
        {
            throw new BusException("请先完成图形验证");
        }
        var cacheCaptcha = await App.Cache.GetAsync<string>(captchaId);
        if (string.IsNullOrEmpty(cacheCaptcha))
        {
            throw new BusException("图形验证码已过期，请刷新");
        }
        if (!cacheCaptcha.Equals(captcha, StringComparison.OrdinalIgnoreCase))
        {
            throw new BusException("图形验证码不正确");
        }
        // 图形验证码一次性：校验通过后立即删除，与账号密码登录一致
        await App.Cache.RemoveAsync(captchaId);

        // 校验手机号格式：1 开头 + 第二位 3~9 + 共 11 位（与前端 /^1[3-9]\d{9}$/ 一致）。
        // 不复用框架的 IsPhone()：其内部正则 [3,5] 是字符类（匹配 3/,/5），会误判 17/18/19 等号段。
        if (string.IsNullOrEmpty(mobile) || !Regex.IsMatch(mobile, @"^1[3-9]\d{9}$"))
        {
            throw new BusException("手机号码格式不正确");
        }

        var options = App.GetOptions<AliSmsOptions>();

        // 防重发：冷却期内禁止再次请求，避免短信轰炸与费用浪费
        var lockKey = GlobalConstants.CachePrefix.SmsLock + mobile;
        if (await App.Cache.GetAsync<string>(lockKey) != null)
        {
            throw new BusException("短信已发送，请注意查收");
        }

        // 生成 6 位随机验证码（RandomNumberGenerator 提供密码学强度随机，优于 new Random()）
        var code = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
        var templateParam = $"{{\"code\":\"{code}\"}}";

        // 按配置决定真实发送还是走固定码（联调阶段关闭 IsEnable 即可不依赖外部凭证）
        var isSuccess = true;
        if (options.IsEnable)
        {
            isSuccess = await SendByAliyun(mobile, options, templateParam);
        }
        else
        {
            code = FixedCode;
        }

        // 验证码本体写入缓存，登录校验时按手机号取出比对
        var codeKey = GlobalConstants.CachePrefix.SmsCode + mobile;
        await App.Cache.SetAsync(codeKey, code, TimeSpan.FromMinutes(options.CodeTtlMinutes), null);

        // 写入冷却锁，TTL 即为可重发间隔
        await App.Cache.SetAsync(lockKey, "1", TimeSpan.FromSeconds(options.SendLockSeconds), null);

        // 落库一条发送记录，便于后续审计与排障（修复源项目里 SaveSmsRecord 定义未调用的缺陷）
        await AddAsync(new Sms
        {
            Phone = mobile,
            Content = templateParam,
            TemplateId = options.TemplateCode,
            SmsOperator = "阿里云SMS",
            IsSuccess = isSuccess
        });

        return true;
    }




    /// <summary>
    /// 调用阿里云 dysmsapi 发送短信
    /// </summary>
    private static async Task<bool> SendByAliyun(string mobile, AliSmsOptions options, string templateParam)
    {
        if (string.IsNullOrEmpty(options.AccessKeyId) || string.IsNullOrEmpty(options.AccessKeySecret))
        {
            throw new BusException("短信服务未配置 AccessKey");
        }
        if (string.IsNullOrEmpty(options.SignName) || string.IsNullOrEmpty(options.TemplateCode))
        {
            throw new BusException("短信服务未配置签名或模板");
        }

        var config = new Config
        {
            AccessKeyId = options.AccessKeyId,
            AccessKeySecret = options.AccessKeySecret,
            Endpoint = string.IsNullOrEmpty(options.Endpoint) ? "dysmsapi.aliyuncs.com" : options.Endpoint
        };
        var client = new AlibabaCloud.SDK.Dysmsapi20170525.Client(config);
        var request = new SendSmsRequest
        {
            PhoneNumbers = mobile,
            SignName = options.SignName,
            TemplateCode = options.TemplateCode,
            TemplateParam = templateParam
        };

        try
        {
            var response = await client.SendSmsWithOptionsAsync(request, new RuntimeOptions());
            // 阿里云返回的 Code 为 OK 才算成功，其余属于业务级失败（如限流、号码黑名单）
            return response?.Body?.Code == "OK";
        }
        catch (TeaException ex)
        {
            // TeaSDK 抛出的异常携带诊断信息，向上抛业务异常由全局过滤器统一包装
            throw new BusException($"短信发送失败：{ex.Message}");
        }
        catch (Exception ex)
        {
            throw new BusException($"短信发送失败：{ex.Message}");
        }
    }
}
