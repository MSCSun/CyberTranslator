using CyberTranslator.Api.Authorization;
using CyberTranslator.Api.Models;
using CyberTranslator.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberTranslator.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/system/operation-logs")]
public sealed class SystemOperationLogController : ControllerBase
{
    private readonly IOperationLogService _operationLogs;

    public SystemOperationLogController(IOperationLogService operationLogs)
    {
        _operationLogs = operationLogs;
    }

    [HttpGet]
    [RequirePermission(RbacPermissions.OperationLogsReadAll)]
    public async Task<ActionResult<PagedOperationLogsResponse>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? keyword = null,
        [FromQuery] string? module = null,
        [FromQuery] string? result = null,
        CancellationToken ct = default)
    {
        return Ok(await _operationLogs.ListAsync(page, pageSize, keyword, module, result, ct));
    }
}
