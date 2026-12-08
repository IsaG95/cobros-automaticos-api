using CobrosApi.DTOs;
using CobrosApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace CobrosApi.Controllers;

[ApiController]
[Route("clientes")]
public class ClientesController : ControllerBase
{
    private readonly ICobrosService _cobrosService;

    public ClientesController(ICobrosService cobrosService)
    {
        _cobrosService = cobrosService;
    }

    [HttpPost]
    [ProducesResponseType(typeof(ClienteResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CrearCliente([FromBody] CrearClienteRequest request)
    {
        var usuario = User.Identity?.Name ?? "sistema-api";
        var cliente = await _cobrosService.CrearClienteAsync(request, usuario);
        return CreatedAtAction(nameof(ObtenerCobrosPorCliente), new { id = cliente.Id }, cliente);
    }

    [HttpGet("{id:int}/cobros")]
    [ProducesResponseType(typeof(List<CobroResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ObtenerCobrosPorCliente(
        int id,
        [FromQuery] string? estado,
        [FromQuery] DateTime? desde,
        [FromQuery] DateTime? hasta)
    {
        var cobros = await _cobrosService.ConsultarCobrosPorClienteAsync(id, estado, desde, hasta);
        return Ok(cobros);
    }
}