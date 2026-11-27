using Asp.Versioning;
using BearPlan.Api.Controllers.Common;
using BearPlan.Common.Enums;
using BearPlan.Core;
using BearPlan.Core.Attributes;
using BearPlan.Core.Exception;
using BearPlan.Core.Pager;
using BearPlatform.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BearPlan.Api.Controllers.Core.System
{

    /// <summary>
    /// 短信
    /// </summary>
    [Route("/api/[controller]/[action]")]
    public class SmsController(ISmsService service) : BaseApiController
    {
        #region 字段

        private readonly ISmsService _service = service ?? throw new ArgumentNullException(nameof(service));
        #endregion

        #region 内部接口

        /// <summary>
        /// 分页
        /// </summary>
        /// <param name="param"></param>
        /// <returns></returns>
        [HttpGet]
        [ApiVersion("1.0", Deprecated = false)]
        public async Task<PagedResults<SmsDTO>> GetPageAsync([FromQuery] SmsParam param) => await _service.GetPageAsync(param);
        /// <summary>
        /// 详情
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        [HttpGet]
        [ApiVersion("1.0", Deprecated = false)]
        public async Task<SmsInfo> GetInfoAsync(long id) => await _service.GetInfoAsync(id);
        /// <summary>
        /// 新增
        /// </summary>
        /// <param name="param"></param>
        /// <returns></returns>
        [HttpPost]
        [ApiVersion("1.0", Deprecated = false)]
        public async Task<long> AddAsync(UpdateSmsParam param) => await _service.AddAsync(param);

        /// <summary>
        /// 编辑
        /// </summary>
        /// <param name="param"></param>
        /// <returns></returns>
        [HttpPut]
        [ApiVersion("1.0", Deprecated = false)]
        public async Task<long> UpdateAsync(UpdateSmsParam param) => await _service.UpdateAsync(param);
        /// <summary>
        /// 删除
        /// </summary>
        /// <param name="ids"></param>
        /// <returns></returns>
        [HttpDelete]
        [ApiVersion("1.0", Deprecated = false)]
        public async Task<int> Delete([FromBody] HashSet<long> ids) => await _service.DeleteAsync(ids);
        #endregion




    }

}
