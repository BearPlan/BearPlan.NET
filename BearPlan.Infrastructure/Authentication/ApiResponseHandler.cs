using System.Text.Encodings.Web;
using BearPlan.Common.Global;
using BearPlan.Common.MultiLanguage.Resources;
using BearPlan.Core;
using BearPlan.Core.Extensions;
using BearPlan.Core.Global;
using BearPlan.Core.Model;
using BearPlan.Core.WebApp;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BearPlan.Infrastructure.Authentication;

public class ApiResponseHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public ApiResponseHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
        UrlEncoder encoder) :
        base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        throw new NotImplementedException();
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.ContentType = "application/json";
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        await Response.WriteAsync(ExcutedResult<object>.FailedResult(data: new
        {
            Status = StatusCodes.Status401Unauthorized,
            ActionError = new ActionError(),
            Message = Language.Sys_HttpUnauthorized,
            Path = App.HttpContext?.Request.Path.Value?.ToLower()
        }, code: StatusCodes.Status401Unauthorized).ToJson());
    }

    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        var loginUserInfo = await App.Cache.GetAsync<LoginUserInfo>(
            GlobalConstants.CachePrefix.BuildOnlineKey(
                App.HttpUser.Id, App.HttpUser.ApiVersion, App.HttpUser.DeviceId));
        if (loginUserInfo.IsNull())
        {
            Response.ContentType = "application/json";
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            await Response.WriteAsync(ExcutedResult<object>.FailedResult(data: new
            {
                Status = StatusCodes.Status401Unauthorized,
                ActionError = new ActionError(),
                Message = Language.Sys_HttpUnauthorized,
                Path = App.HttpContext?.Request.Path.Value?.ToLower()
            }, code: StatusCodes.Status401Unauthorized).ToJson());
        }
        else
        {
            Response.ContentType = "application/json";
            Response.StatusCode = StatusCodes.Status403Forbidden;
            await Response.WriteAsync(ExcutedResult<object>.FailedResult(data: new
            {
                Status = StatusCodes.Status403Forbidden,
                ActionError = new ActionError(),
                Message = Language.Sys_HttpForbidden,
                Path = App.HttpContext?.Request.Path.Value?.ToLower()
            }, code: StatusCodes.Status403Forbidden).ToJson());
        }
    }
}
