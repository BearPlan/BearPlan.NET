using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using Asp.Versioning;
using BearPlan.Api.Controllers.Common;
using BearPlan.Core.Exception;
using BearPlan.Core.Pager;
using BearPlan.Core.WebApp;
using BearPlan.Core;
using BearPlan.Core.ConfigOptions;
using BearPlan.IBusiness;
using BearPlan.Models.Core.Monitor;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BearPlan.Api.Controllers.Core.Permission;

/// <summary>
/// 在线用户
/// </summary>
[Route("/api/[controller]/[action]")]
public class OnlineUserController(IOnlineUserService service) : BaseApiController
{
    #region 字段

    private readonly IOnlineUserService _service = service ?? throw new ArgumentNullException(nameof(service));
    #endregion

    #region 对内接口

    /// <summary>
    /// 在线用户列表
    /// </summary>
    /// <param name="param"></param>
    /// <returns></returns>
    [HttpGet]
    [ApiVersion("1.0", Deprecated = false)]
    public async Task<PagedResults<OnlineUserDTO>> GetPageAsync([FromQuery] OnlineUserParam param) => await _service.GetPageAsync(param);

    /// <summary>
    /// 强制登出单设备（按用户 + 客户端类型 + 设备ID 三段定位唯一在线会话）
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <param name="apiVersion">客户端类型（VersionEnum 名，如 Pc）</param>
    /// <param name="deviceId">设备ID，无设备头时为空</param>
    /// <returns></returns>
    [HttpDelete]
    [ApiVersion("1.0", Deprecated = false)]
    public async Task DropOutAsync([FromQuery] long userId, [FromQuery] string apiVersion, [FromQuery] string deviceId)
    {
        await _service.DropOutAsync(userId, apiVersion, deviceId);
    }

    /// <summary>
    /// 强制登出用户所有在线设备
    /// </summary>
    /// <param name="userId">用户ID</param>
    /// <returns></returns>
    [HttpDelete]
    [ApiVersion("1.0", Deprecated = false)]
    public async Task DropOutAllAsync([FromQuery] long userId)
    {
        await _service.DropOutAllAsync(userId);
    }
    #endregion
}
