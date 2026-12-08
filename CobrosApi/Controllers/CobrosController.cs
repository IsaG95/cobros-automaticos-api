using CobrosApi.DTOs;
using CobrosApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace CobrosApi.Controllers;

[ApiController]
[Route("cobros")]
public class CobrosController : ControllerBase
{
    private readonly ICobrosService _cobrosService;

    public CobrosController(ICobrosService cobrosService)
    {
        _cobrosService = cobrosService;
    }

    [HttpPost]
    [ProducesResponseType(typeof(CobroResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RegistrarCobro([FromBody] CrearCobroRequest request)
    {
        var usuario = User.Identity?.Name ?? "sistema-api";
        var cobro = await _cobrosService.RegistrarCobroAsync(request, usuario);
        return StatusCode(StatusCodes.Status201Created, cobro);
    }

    [HttpPost("{id:int}/procesar")]
    [ProducesResponseType(typeof(CobroResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ProcesarCobro(int id)
    {
        var usuario = User.Identity?.Name ?? "sistema-api";
        var cobro = await _cobrosService.ProcesarCobroAsync(id, usuario);
        return Ok(cobro);
    }

    [HttpPost("lotes/procesar")]
    [ProducesResponseType(typeof(ProcesarLoteResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ProcesarLote([FromBody] ProcesarLoteRequest request)
    {
        var usuario = User.Identity?.Name ?? "sistema-api";
        var resumen = await _cobrosService.ProcesarLoteAsync(request, usuario);
        return Ok(resumen);
    }
}