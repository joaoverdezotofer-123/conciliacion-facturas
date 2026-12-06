using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;

namespace tesis.Backend.Api.Controllers;

/// <summary>Dashboard con datos reales de los repositorios, cacheado por 1 hora.</summary>
[ApiController]
[Route("api/dashboard")]
[Authorize]
public sealed class DashboardController(IDashboardService dashboardService) : ControllerBase
{
    [HttpGet("summary")]
    [ProducesResponseType<DashboardSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary(CancellationToken cancellationToken)
    {
        var summary = await dashboardService.GetSummaryAsync(null, null, null, null, cancellationToken);
        return Ok(summary);
    }
}


