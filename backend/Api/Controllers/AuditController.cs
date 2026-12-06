using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using tesis.Backend.Application.DTOs;
using tesis.Backend.Application.Interfaces;

namespace tesis.Backend.Api.Controllers;

/// <summary>
/// Consulta del registro de auditoría de acciones del sistema. Restringido a Administrador y Auditor
/// (política de solo lectura de trazabilidad de seguridad); el rol Usuario no necesita ver la auditoría global.
/// </summary>
[ApiController]
[Route("api/audit")]
[Authorize(Roles = "Administrador,Auditor")]
public sealed class AuditController(IAuditService auditService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<AuditLogDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AuditLogDto>>> GetAll(CancellationToken cancellationToken)
    {
        var entries = await auditService.GetAllAsync(cancellationToken);
        return Ok(entries);
    }
}
