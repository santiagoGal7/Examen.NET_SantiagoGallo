using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AutoTallerManager.Application.DTOs.Clientes;
using AutoTallerManager.Application.Interfaces;
using AutoTallerManager.Domain.Entities;
using Mapster;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AutoTallerManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class VehiculosController : ControllerBase
{
    private readonly IUnitOfWork _unitOfWork;

    public VehiculosController(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    [HttpGet]
    [HttpGet("listar-vehiculos")]
    [Authorize(Roles = "Recepcionista,Mecanico,Admin")]
    public async Task<IActionResult> ListarVehiculos(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? vin = null,
        [FromQuery] string? marca = null,
        [FromQuery] string? modelo = null,
        [FromQuery] int? anioDesde = null,
        [FromQuery] int? anioHasta = null)
    {
        var query = _unitOfWork.Repository<Vehiculo>()
            .Find(v => true)
            .Include(v => v.HistorialesKilometraje)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(vin))
        {
            var vinFilter = vin!.Trim();
            query = query.Where(v => v.VIN == vinFilter);
        }

        if (!string.IsNullOrWhiteSpace(marca))
        {
            var marcaFilter = marca!.Trim();
            query = query.Where(v => EF.Functions.ILike(v.Marca, $"%{marcaFilter}%"));
        }

        if (!string.IsNullOrWhiteSpace(modelo))
        {
            var modeloFilter = modelo!.Trim();
            query = query.Where(v => EF.Functions.ILike(v.Modelo, $"%{modeloFilter}%"));
        }

        if (anioDesde.HasValue)
        {
            query = query.Where(v => v.Anio >= anioDesde.Value);
        }

        if (anioHasta.HasValue)
        {
            query = query.Where(v => v.Anio <= anioHasta.Value);
        }

        query = query.OrderBy(v => v.Marca).ThenBy(v => v.Modelo);

        var totalCount = await query.CountAsync();

        var actualPage = pageNumber < 1 ? 1 : pageNumber;
        var actualSize = pageSize < 1 ? 10 : pageSize;

        var items = await query
            .Skip((actualPage - 1) * actualSize)
            .Take(actualSize)
            .ToListAsync();

        Response.Headers["X-Total-Count"] = totalCount.ToString();
        Response.Headers["Access-Control-Expose-Headers"] = "X-Total-Count";

        var respuesta = items.Adapt<List<VehiculoResponseDto>>();
        return Ok(respuesta);
    }

    [HttpPost]
    [Authorize(Roles = "Recepcionista,Admin")]
    public async Task<ActionResult<VehiculoResponseDto>> CrearVehiculo([FromBody] CrearVehiculoClienteDto dto)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var clienteExiste = await _unitOfWork.Repository<Cliente>()
            .AnyAsync(c => c.Id == dto.ClienteId);

        if (!clienteExiste)
        {
            return NotFound(new { mensaje = "El cliente especificado no existe." });
        }

        var vinNormalizado = dto.VIN.Trim().ToUpperInvariant();
        var vinExiste = await _unitOfWork.Repository<Vehiculo>()
            .AnyAsync(v => v.VIN.ToUpper() == vinNormalizado);

        if (vinExiste)
        {
            return BadRequest(new { mensaje = $"El numero VIN '{dto.VIN}' ya se encuentra registrado." });
        }

        var vehiculo = new Vehiculo
        {
            IdCliente = dto.ClienteId,
            Marca = dto.Marca,
            Modelo = dto.Modelo,
            Anio = dto.Anio,
            VIN = vinNormalizado,
            HistorialesKilometraje = new List<HistorialKilometraje>
            {
                new()
                {
                    Kilometraje = dto.Kilometraje,
                    FechaLectura = DateTime.UtcNow,
                    OrigenLectura = "Registro Inicial"
                }
            }
        };

        await _unitOfWork.Repository<Vehiculo>().AddAsync(vehiculo);
        await _unitOfWork.SaveChangesAsync();

        var respuesta = vehiculo.Adapt<VehiculoResponseDto>();
        return CreatedAtAction(nameof(ListarVehiculos), new { id = vehiculo.Id }, respuesta);
    }
}

