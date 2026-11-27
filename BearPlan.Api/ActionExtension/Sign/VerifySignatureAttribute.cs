using System;
using System.Threading.Tasks;
using BearPlan.Common.Global;
using BearPlan.Common.MultiLanguage.Resources;
using BearPlan.Core;
using BearPlan.Core.Extensions;
using BearPlan.Core.Global;
using BearPlan.Core.Model;
using BearPlan.Core.Utils;
using BearPlan.IBusiness;
using BearPlan.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace BearPlan.Api.ActionExtension.Sign;

/// <summary>
/// 接口对外签名验证
/// </summary>
public class VerifySignatureAttribute : BaseActionFilter
{
    /// <summary>
    /// Action执行之前执行
    /// </summary>
    /// <param name="filterContext"></param>
    public override async Task OnActionExecuting(ActionExecutingContext filterContext)
    {
        //判断是否需要签名
        if (filterContext.ContainsFilter<IgnoreVerifySignatureAttribute>())
            return;
        HttpContext = filterContext.HttpContext;
        var request = filterContext.HttpContext.Request;

        var appId = request.Headers["appId"].ToString();
        if (appId.IsNullOrEmpty())
        {
            filterContext.Result = new ContentResult
            {
                Content = ExcutedResult.FailedResult(string.Format(Language.Arg0_required, "appId")).ToJson(),
                ContentType = "application/json; charset=utf-8",
                StatusCode = StatusCodes.Status400BadRequest
            };

            return;
        }

        var time = request.Headers["time"].ToString();
        if (time.IsNullOrEmpty())
        {
            filterContext.Result = new ContentResult
            {
                Content = ExcutedResult.FailedResult(string.Format(Language.Arg0_required, "time")).ToJson(),
                ContentType = "application/json; charset=utf-8",
                StatusCode = StatusCodes.Status400BadRequest
            };
            return;
        }

        if (time.ToDateTime() < DateTime.Now.AddMinutes(-5) || time.ToDateTime() > DateTime.Now.AddMinutes(5))
        {
            filterContext.Result = new ContentResult
            {
                Content = ExcutedResult.FailedResult("time过期").ToJson(),
                ContentType = "application/json; charset=utf-8",
                StatusCode = StatusCodes.Status400BadRequest
            };

            return;
        }

        var guid = request.Headers["guid"].ToString();
        if (guid.IsNullOrEmpty())
        {


            filterContext.Result = new ContentResult
            {
                Content = ExcutedResult.FailedResult(string.Format(Language.Arg0_required, "guid")).ToJson(),
                ContentType = "application/json; charset=utf-8",
                StatusCode = StatusCodes.Status400BadRequest
            };
            return;
        }

        var guidKey = $"ApiGuid_{guid}";
        if (!App.Cache.GetAsync<string>(guidKey).IsNullOrEmpty())
        {
            await App.Cache.SetAsync(guidKey, "1", null, null);
        }
        else
        {
            filterContext.Result = new ContentResult
            {
                Content = ExcutedResult.FailedResult(Language.Error_DuplicateCallNotAllowed).ToJson(),
                ContentType = "application/json; charset=utf-8",
                StatusCode = StatusCodes.Status400BadRequest
            };
            return;
        }

        request.EnableBuffering();
        var body = request.Body.ReadToString();

        var sign = request.Headers["sign"].ToString();
        if (sign.IsNullOrEmpty())
        {
            filterContext.Result = new ContentResult
            {
                Content = ExcutedResult.FailedResult(string.Format(Language.Arg0_required, "sign")).ToJson(),
                ContentType = "application/json; charset=utf-8",
                StatusCode = StatusCodes.Status400BadRequest
            };
            return;
        }

        var appSecretModel = await filterContext.HttpContext.RequestServices.GetRequiredService<IAppSecretService>()
            .GetIQueryable(x => x.AppId == appId).FirstAsync();
        if (appSecretModel.IsNull())
        {
            UpdateAppSecretParam param = new UpdateAppSecretParam
            {
                AppId = appId
            };
            filterContext.Result = new ContentResult
            {
                Content = ExcutedResult.FailedResult(ValidationError.NotExist(param, nameof(Language.Sys_AppSecret),
                    nameof(param.AppId))).ToJson(),
                ContentType = "application/json; charset=utf-8",
                StatusCode = StatusCodes.Status400BadRequest
            };

            return;
        }

        var newSign = BuildApiSign(appId, appSecretModel.AppSecretKey, guid, time.ToDateTime(), body);
        if (sign != newSign)
        {
            var msg =
                $@"Signature error!
                        headers:{request.Headers.ToJson()}
                        body:{body}
                        Pass in sign{sign}
                        Correct sign:{newSign}";
            filterContext.Result = new ContentResult
            {
                Content = ExcutedResult.FailedResult(msg).ToJson(),
                ContentType = "application/json; charset=utf-8",
                StatusCode = StatusCodes.Status400BadRequest
            };
        }
    }

    /// <summary>
    /// 生成接口签名sign
    /// 注：md5(appId+time+guid+body+appSecret)
    /// </summary>
    /// <param name="appId">应用Id</param>
    /// <param name="appSecret">应用密钥</param>
    /// <param name="guid">唯一GUID</param>
    /// <param name="time">时间</param>
    /// <param name="body">请求体</param>
    /// <returns></returns>
    private string BuildApiSign(string appId, string appSecret, string guid, DateTime time, string body)
    {
        return $"{appId}{time:yyyy-MM-dd HH:mm:ss}{guid}{body}{appSecret}".ToMd5String();
    }
}
