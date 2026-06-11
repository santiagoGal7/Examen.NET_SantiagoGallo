using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AutoTallerManager.Application.DTOs;
using AutoTallerManager.Application.Interfaces;
using AutoTallerManager.Domain.Entities;
using Mapster;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;

namespace AutoTallerManager.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin,Mecanico,Recepcionista")]
public class RepuestosController : ControllerBase
{
    private readonly IUnitOfWork _unitOfWork;

    public RepuestosController(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork ?? throw new ArgumentNullException(nameof(unitOfWork));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> AltaRepuesto([FromBody] CrearRepuestoDto dto)
    {
        
        if (!ModelState.IsValid)
        {
            return BadRequest(ModelState);
        }

        var repuesto = dto.Adapt<Repuesto>();
        repuesto.Activo = true;

        var repository = _unitOfWork.Repository<Repuesto>();
        await repository.AddAsync(repuesto);
        await _unitOfWork.CompleteAsync();

        return Created(string.Empty, new { id = repuesto.Id, mensaje = "Repuesto registrado en el catálogo del taller con éxito." });
    }
    
    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> BajaRepuesto(int id)
    {
        var repository = _unitOfWork.Repository<Repuesto>();
        var repuesto = await repository.GetByIntIdAsync(id);
        if (repuesto == null)
        {
            return NotFound(new { mensaje = "El repuesto especificado no existe." });
        }

        // Baja física (o lógica si se prefiere)
        // Usaremos eliminación lógica por seguridad
        repuesto.Activo = false;
        await _unitOfWork.CompleteAsync();

        return Ok(new { mensaje = "Repuesto dado de baja lógicamente con éxito." });
    }

    [HttpGet]
    [Authorize(Roles = "Admin,Mecanico,Recepcionista")]
    public async Task<IActionResult> ListarRepuestos([FromQuery] int pageNumber = 1, [FromQuery] int pageSize = 10, [FromQuery] string? q = null)
    {
        const int maxPageSize = 100;
        var actualSize = pageSize < 1 ? 10 : Math.Min(pageSize, maxPageSize);

        var repo = _unitOfWork.Repository<Repuesto>();
        var query = repo.Find(r => r.Activo).AsNoTracking();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var filtro = q.Trim();
            query = query.Where(r => EF.Functions.ILike(r.Codigo, $"%{filtro}%") || EF.Functions.ILike(r.Descripcion, $"%{filtro}%"));
        }

        var totalCount = await query.CountAsync();

        var items = await query
            .Skip((pageNumber < 1 ? 0 : (pageNumber - 1)) * actualSize)
            .Take(actualSize)
            .ToListAsync();

        Response.Headers["X-Total-Count"] = totalCount.ToString();
        Response.Headers["Access-Control-Expose-Headers"] = "X-Total-Count";
        return Ok(items);
    }

    [HttpPost("reservas")]
    [Authorize(Roles = "Recepcionista,Admin")]
    public async Task<IActionResult> ReservarRepuesto([FromBody] AutoTallerManager.Application.DTOs.ReservarRepuestoDto dto)
    {
        if (!ModelState.IsValid)
            return BadRequest(ModelState);

        var repuestoRepo = _unitOfWork.Repository<Repuesto>();
        var reservaRepo = _unitOfWork.Repository<RepuestoReserva>();
        var ordenRepo = _unitOfWork.Repository<OrdenServicio>();

        var repuesto = await repuestoRepo.GetByIntIdAsync(dto.RepuestoId);
        if (repuesto == null)
            return NotFound(new { mensaje = "Repuesto no encontrado." });

        var orden = await ordenRepo.GetByIntIdAsync(dto.OrdenServicioId);
        if (orden == null)
            return NotFound(new { mensaje = "Orden no encontrada." });

        var disponible = repuesto.Stock - repuesto.Reservado;
        if (dto.Cantidad <= 0 || dto.Cantidad > disponible)
            return BadRequest(new { mensaje = "Cantidad inválida o stock insuficiente para reservar." });

        await _unitOfWork.BeginTransactionAsync();
        try
        {
            var reserva = new RepuestoReserva
            {
                OrdenServicioId = dto.OrdenServicioId,
                RepuestoId = dto.RepuestoId,
                Cantidad = dto.Cantidad
            };

            await reservaRepo.AddAsync(reserva);
            repuesto.Reservado += dto.Cantidad;
            repuesto.StockBajo = (repuesto.Stock - repuesto.Reservado) < repuesto.StockMinimo;
            repuestoRepo.Update(repuesto);

            await _unitOfWork.CompleteAsync();
            await _unitOfWork.CommitTransactionAsync();
            return Created(string.Empty, new { mensaje = "Reserva creada con éxito.", reservaId = reserva.Id });
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync();
            throw;
        }
    }

    [HttpPost("consumos")]
    [Authorize(Roles = "Mecanico,Admin")]
    public async Task<IActionResult> ConsumirRepuestos([FromBody] AutoTallerManager.Application.DTOs.ConsumirRepuestoDto dto)
    {
        var reservaRepo = _unitOfWork.Repository<RepuestoReserva>();
        var repuestoRepo = _unitOfWork.Repository<Repuesto>();

        var reservas = reservaRepo.Find(r => r.OrdenServicioId == dto.OrdenServicioId).ToList();
        if (!reservas.Any())
            return NotFound(new { mensaje = "No hay reservas asociadas a la orden." });

        await _unitOfWork.BeginTransactionAsync();
        try
        {
            foreach (var reserva in reservas)
            {
                var repuesto = await repuestoRepo.GetByIntIdAsync(reserva.RepuestoId);
                if (repuesto == null)
                    continue; // saltar si no existe

                if (repuesto.Stock < reserva.Cantidad)
                {
                    await _unitOfWork.RollbackTransactionAsync();
                    return BadRequest(new { mensaje = $"Stock insuficiente para el repuesto {repuesto.Id}." });
                }

                repuesto.Stock -= reserva.Cantidad;
                repuesto.Reservado = Math.Max(0, repuesto.Reservado - reserva.Cantidad);
                repuesto.StockBajo = (repuesto.Stock - repuesto.Reservado) < repuesto.StockMinimo;
                repuestoRepo.Update(repuesto);

                reservaRepo.Remove(reserva);
            }

            await _unitOfWork.CompleteAsync();
            await _unitOfWork.CommitTransactionAsync();
            return Ok(new { mensaje = "Consumo aplicado y stock actualizado." });
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync();
            throw;
        }
    }

    [HttpPost("liberaciones")]
    [Authorize(Roles = "Recepcionista,Admin")]
    public async Task<IActionResult> LiberarReservas([FromBody] AutoTallerManager.Application.DTOs.LiberarRepuestoDto dto)
    {
        var reservaRepo = _unitOfWork.Repository<RepuestoReserva>();
        var repuestoRepo = _unitOfWork.Repository<Repuesto>();

        var reservas = reservaRepo.Find(r => r.OrdenServicioId == dto.OrdenServicioId).ToList();
        if (!reservas.Any())
            return NotFound(new { mensaje = "No hay reservas asociadas a la orden." });

        await _unitOfWork.BeginTransactionAsync();
        try
        {
            foreach (var reserva in reservas)
            {
                var repuesto = await repuestoRepo.GetByIntIdAsync(reserva.RepuestoId);
                if (repuesto == null)
                    continue;

                repuesto.Reservado = Math.Max(0, repuesto.Reservado - reserva.Cantidad);
                repuesto.StockBajo = (repuesto.Stock - repuesto.Reservado) < repuesto.StockMinimo;
                repuestoRepo.Update(repuesto);

                reservaRepo.Remove(reserva);
            }

            await _unitOfWork.CompleteAsync();
            await _unitOfWork.CommitTransactionAsync();
            return Ok(new { mensaje = "Reservas liberadas y stock disponible actualizado." });
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync();
            throw;
        }
    }

    [HttpGet("{id}")]
    [Authorize(Roles = "Admin,Mecanico,Recepcionista")]
    public async Task<IActionResult> ObtenerPorId(int id)
    {
        var repository = _unitOfWork.Repository<Repuesto>();
        var repuesto = await repository.GetByIntIdAsync(id);

        if (repuesto == null)
        {
            return NotFound(new { mensaje = "El repuesto especificado no existe." });
        }

        return Ok(repuesto);
    }
}
