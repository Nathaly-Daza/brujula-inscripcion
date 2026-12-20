using Brujula.Api.Dtos;
using Brujula.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Brujula.Api.Controllers;

[ApiController]
[Route("api/contactos")]
public class ContactosController : ControllerBase
{
    private readonly IContactoService _svc;
    private const string DemoToken = "demo-token-2026";

    public ContactosController(IContactoService svc) { _svc = svc; }

    // POST /api/contactos — público (formulario de la landing)
    [HttpPost]
    [ProducesResponseType(typeof(ContactoResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Post([FromBody] CrearContactoRequest req)
    {
        if (req is null) return BadRequest(Problem(400, "Cuerpo inválido", "El cuerpo debe ser un JSON válido."));

        var (ok, errores) = await _svc.CrearAsync(req);
        if (errores is not null)
            return BadRequest(Problem(400, "Validación fallida", "Uno o más campos no son válidos.", errores));

        //return CreatedAtAction(nameof(Get), new { id = ok!.Id }, ok);
        return StatusCode(StatusCodes.Status201Created, ok);
    }

    // GET /api/contactos — interno (pantalla de audiencia). Requiere auth simulada.
    [HttpGet]
    [ProducesResponseType(typeof(PaginacionResponse<ContactoAudienciaDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(
        [FromQuery] string? ciudad,
        [FromQuery] string? canal,
        [FromQuery] string? correo,
        [FromQuery] int? cursor,
        [FromQuery] int pageSize = 20)
    {
        var auth = Request.Headers["Authorization"].ToString();
        if (auth != $"Bearer {DemoToken}")
            return Unauthorized(Problem(401, "No autorizado", "Token de analista requerido."));

        var res = await _svc.ListarAsync(ciudad, canal, correo, cursor, pageSize);
        return Ok(res);
    }

    private static ProblemDetails Problem(int status, string title, string detail, object? errors = null)
    {
        var p = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Type = $"https://httpstatuses.io/{status}",
        };
        if (errors is not null) p.Extensions["errors"] = errors;
        return p;
    }
}