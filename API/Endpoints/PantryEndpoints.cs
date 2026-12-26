using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Nexodus_Back.API.Extensions;
using Nexodus_Back.API.Filters;
using Nexodus_Back.Application.DTOs.Diet;
using Nexodus_Back.Application.Interfaces;

namespace Nexodus_Back.API.Endpoints;

public static class PantryEndpoints
{
    public static void MapPantryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/pantry")
            .WithTags("Pantry")
            .RequireAuthorization();

        // Obtener despensa del usuario
        group.MapGet("/", async (IPantryService service, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            var items = await service.GetUserPantryAsync(userId, ct);
            return Results.Ok(items);
        })
        .WithName("GetUserPantry")
        .WithSummary("Obtiene los ingredientes disponibles en la despensa del usuario")
        .Produces<List<PantryItemDto>>(StatusCodes.Status200OK);

        // Agregar ingrediente a la despensa
        group.MapPost("/", async (CreatePantryItemDto dto, IPantryService service, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            var item = await service.AddItemAsync(userId, dto, ct);
            return Results.Created($"/api/pantry/{item.Id}", item);
        })
        .AddEndpointFilter<ValidationFilter<CreatePantryItemDto>>()
        .WithName("AddPantryItem")
        .WithSummary("Agrega un ingrediente a la despensa del usuario")
        .Produces<PantryItemDto>(StatusCodes.Status201Created)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest);

        // Agregar múltiples ingredientes en lote a la despensa
        group.MapPost("/bulk", async (List<CreatePantryItemDto> dtos, IPantryService service, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            var items = await service.BulkAddItemsAsync(userId, dtos, ct);
            return Results.Ok(items);
        })
        .AddEndpointFilter<ValidationFilter<List<CreatePantryItemDto>>>()
        .RequireRateLimiting("BulkPolicy")
        .WithName("BulkAddPantryItems")
        .WithSummary("Agrega múltiples ingredientes en bloque a la despensa")
        .Produces<List<PantryItemDto>>(StatusCodes.Status200OK)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

        // Actualizar cantidad o categoría de un ingrediente en la despensa
        group.MapPut("/{id:guid}", async (Guid id, UpdatePantryItemDto dto, IPantryService service, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            var updated = await service.UpdateItemAsync(id, userId, dto, ct);
            return Results.Ok(updated);
        })
        .AddEndpointFilter<ValidationFilter<UpdatePantryItemDto>>()
        .WithName("UpdatePantryItem")
        .WithSummary("Actualiza los detalles o cantidad de un ingrediente en la despensa")
        .Produces<PantryItemDto>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesValidationProblem(StatusCodes.Status400BadRequest);

        // Eliminar ingrediente de la despensa
        group.MapDelete("/{id:guid}", async (Guid id, IPantryService service, ClaimsPrincipal user, CancellationToken ct) =>
        {
            var userId = user.GetUserId();
            await service.DeleteItemAsync(id, userId, ct);
            return Results.NoContent();
        })
        .WithName("DeletePantryItem")
        .WithSummary("Elimina un ingrediente de la despensa del usuario")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);
    }
}

