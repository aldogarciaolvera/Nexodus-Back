using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Nexodus_Back.Application.DTOs;
using Nexodus_Back.Application.Interfaces;
using Nexodus_Back.Core.Entities;
using Nexodus_Back.Core.Exceptions;
using Nexodus_Back.Core.Interfaces;

namespace Nexodus_Back.Application.Services;

/// <summary>
/// Provides routine management operations and exercise association.
/// </summary>
public class RoutineService(
    IRoutineRepository routineRepository,
    IExerciseRepository exerciseRepository,
    IStorageService storageService) : IRoutineService
{
    private readonly IRoutineRepository _routineRepository = routineRepository ?? throw new ArgumentNullException(nameof(routineRepository));
    private readonly IExerciseRepository _exerciseRepository = exerciseRepository ?? throw new ArgumentNullException(nameof(exerciseRepository));
    private readonly IStorageService _storageService = storageService ?? throw new ArgumentNullException(nameof(storageService));

    private static List<WarmupExerciseDto>? DeserializeWarmup(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<List<WarmupExerciseDto>>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? SerializeWarmup(List<WarmupExerciseDto>? list)
    {
        if (list == null || list.Count == 0) return null;
        return JsonSerializer.Serialize(list);
    }

    public async Task<IEnumerable<RoutineDto>> GetAllRoutinesAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var routines = await _routineRepository.GetAllByUserIdAsync(userId, cancellationToken);
        
        return routines.Select(r => new RoutineDto(
            r.Id,
            r.Name,
            r.Description,
            r.DifficultyLevel,
            r.TargetDay,
            [], // Sin detalle para listado general por rendimiento
            r.CreatedAt,
            r.UpdatedAt,
            r.IsAiGenerated,
            r.WarmupMinutes,
            DeserializeWarmup(r.WarmupExercisesJson),
            r.IncludeCardio,
            r.CardioMinutes,
            r.CardioType,
            r.RoutineType,
            r.IsTemplate,
            r.Purpose,
            r.RoutineExercises?.Count ?? 0
        ));
    }

    public async Task<RoutineDto> GetRoutineByIdAsync(Guid id, Guid userId, CancellationToken cancellationToken = default)
    {
        var routine = await _routineRepository.GetByIdAsync(id, userId, cancellationToken);
        if (routine == null) throw new NotFoundException($"Routine with ID {id} not found.");

        return await MapToRoutineDtoAsync(routine);
    }

    private async Task<RoutineDto> MapToRoutineDtoAsync(Routine routine)
    {
        var exerciseTasks = routine.RoutineExercises.Select(async re =>
        {
            ExerciseDto? exDto = null;
            if (re.Exercise != null)
            {
                var gifTask = string.IsNullOrEmpty(re.Exercise.GifS3Key) ? null : _storageService.GetFileUrlAsync(re.Exercise.GifS3Key);
                var thumbTask = string.IsNullOrEmpty(re.Exercise.ThumbS3Key) ? null : _storageService.GetFileUrlAsync(re.Exercise.ThumbS3Key);

                var gifUrl = gifTask != null ? await gifTask : null;
                var thumbUrl = thumbTask != null ? await thumbTask : null;

                exDto = new ExerciseDto(
                    re.Exercise.Id,
                    re.Exercise.ExternalId,
                    re.Exercise.Name,
                    re.Exercise.BodyPart,
                    re.Exercise.Muscle,
                    re.Exercise.Equipment,
                    re.Exercise.Category,
                    re.Exercise.Instructions,
                    gifUrl,
                    thumbUrl
                );
            }

            return new RoutineExerciseDto(
                re.ExerciseId,
                re.Sets,
                re.Reps,
                re.RestTimeInSeconds,
                re.Weight,
                exDto
            );
        });

        var exercisesList = (await Task.WhenAll(exerciseTasks)).ToList();

        return new RoutineDto(
            routine.Id,
            routine.Name,
            routine.Description,
            routine.DifficultyLevel,
            routine.TargetDay,
            exercisesList,
            routine.CreatedAt,
            routine.UpdatedAt,
            routine.IsAiGenerated,
            routine.WarmupMinutes,
            DeserializeWarmup(routine.WarmupExercisesJson),
            routine.IncludeCardio,
            routine.CardioMinutes,
            routine.CardioType,
            routine.RoutineType,
            routine.IsTemplate,
            routine.Purpose
        );
    }

    public async Task<RoutineDto> CreateRoutineAsync(Guid userId, CreateRoutineDto dto, CancellationToken cancellationToken = default)
    {
        var routine = new Routine
        {
            UserId = userId,
            Name = dto.Name,
            Description = dto.Description,
            DifficultyLevel = dto.DifficultyLevel,
            TargetDay = dto.TargetDay,
            IsAiGenerated = dto.IsAiGenerated,
            WarmupMinutes = dto.WarmupMinutes,
            WarmupExercisesJson = SerializeWarmup(dto.WarmupExercises),
            IncludeCardio = dto.IncludeCardio,
            CardioMinutes = dto.IncludeCardio ? dto.CardioMinutes : null,
            CardioType = dto.IncludeCardio ? dto.CardioType : null,
            RoutineType = string.IsNullOrWhiteSpace(dto.RoutineType) ? "Strength" : dto.RoutineType,
            IsTemplate = false,
            Purpose = dto.Purpose
        };

        await PopulateRoutineExercisesAsync(routine, dto.Exercises, cancellationToken);

        var created = await _routineRepository.AddAsync(routine, cancellationToken);
        var loaded = await _routineRepository.GetByIdAsync(created.Id, userId, cancellationToken);
        return await MapToRoutineDtoAsync(loaded ?? created);
    }
    
    public async Task DeleteRoutineAsync(Guid id, Guid userId, CancellationToken cancellationToken = default)
    {
        var routine = await _routineRepository.GetByIdAsync(id, userId, cancellationToken);
        if (routine == null) throw new NotFoundException($"Routine with ID {id} not found.");

        await _routineRepository.DeleteAsync(routine, cancellationToken);
    }

    public async Task<RoutineDto> UpdateRoutineAsync(Guid id, Guid userId, CreateRoutineDto dto, CancellationToken cancellationToken = default)
    {
        var routine = await _routineRepository.GetByIdAsync(id, userId, cancellationToken);
        if (routine == null) throw new NotFoundException($"Routine with ID {id} not found.");

        routine.Name = dto.Name;
        routine.Description = dto.Description;
        routine.DifficultyLevel = dto.DifficultyLevel;
        routine.TargetDay = dto.TargetDay;
        routine.WarmupMinutes = dto.WarmupMinutes;
        routine.WarmupExercisesJson = SerializeWarmup(dto.WarmupExercises);
        routine.IncludeCardio = dto.IncludeCardio;
        routine.CardioMinutes = dto.IncludeCardio ? dto.CardioMinutes : null;
        routine.CardioType = dto.IncludeCardio ? dto.CardioType : null;
        if (!string.IsNullOrWhiteSpace(dto.RoutineType))
        {
            routine.RoutineType = dto.RoutineType;
        }
        routine.Purpose = dto.Purpose;
        routine.UpdatedAt = DateTimeOffset.UtcNow;
        // Once a routine is marked as AI-generated, it remains flagged as AI-generated
        if (!routine.IsAiGenerated && dto.IsAiGenerated)
        {
            routine.IsAiGenerated = true;
        }

        await ReconcileRoutineExercisesAsync(routine, dto.Exercises, cancellationToken);

        await _routineRepository.UpdateAsync(routine, cancellationToken);

        return await GetRoutineByIdAsync(id, userId, cancellationToken);
    }

    private sealed record StretchingTemplateItemJson(
        string ExternalId,
        int Sets,
        int HoldSeconds,
        int RestSeconds,
        string? Unit);

    private sealed record StretchingTemplateSpec(
        string Key,
        string Name,
        string Description,
        string Purpose,
        string Difficulty,
        List<StretchingTemplateItemJson> Items);

    private sealed record StretchingTemplatesFileJson(
        int Version,
        int Count,
        List<StretchingTemplateSpec> Templates);

    private static readonly Lazy<List<StretchingTemplateSpec>> StretchingTemplatesLazy = new(LoadStretchingTemplates);

    private static List<StretchingTemplateSpec> LoadStretchingTemplates()
    {
        var candidates = new[]
        {
            System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "BD", "Esquemas", "stretching-templates.json"),
            System.IO.Path.Combine(AppContext.BaseDirectory, "BD", "Esquemas", "stretching-templates.json")
        };

        var filePath = candidates.FirstOrDefault(System.IO.File.Exists);
        if (string.IsNullOrEmpty(filePath))
        {
            return [];
        }

        var json = System.IO.File.ReadAllText(filePath);
        var parsed = JsonSerializer.Deserialize<StretchingTemplatesFileJson>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        return parsed?.Templates ?? [];
    }

    private static List<StretchingTemplateSpec> StretchingTemplates => StretchingTemplatesLazy.Value;

    public async Task<List<RoutineDto>> GetStretchingTemplatesAsync(CancellationToken cancellationToken = default)
    {
        var allExercises = await _exerciseRepository.GetAllCatalogAsync(cancellationToken);
        var byExternalId = allExercises
            .Where(e => !string.IsNullOrWhiteSpace(e.ExternalId))
            .ToDictionary(e => e.ExternalId, e => e, StringComparer.OrdinalIgnoreCase);

        var urlCache = new Dictionary<string, string?>(StringComparer.Ordinal);
        var result = new List<RoutineDto>();
        foreach (var spec in StretchingTemplates)
        {
            var exercises = new List<RoutineExerciseDto>();
            foreach (var item in spec.Items)
            {
                if (!byExternalId.TryGetValue(item.ExternalId, out var ex)) continue;
                var gifUrl = await GetCachedFileUrlAsync(ex.GifS3Key, urlCache);
                var thumbUrl = await GetCachedFileUrlAsync(ex.ThumbS3Key, urlCache);

                exercises.Add(new RoutineExerciseDto(
                    ex.Id,
                    item.Sets,
                    item.HoldSeconds,
                    item.RestSeconds,
                    0,
                    new ExerciseDto(
                        ex.Id,
                        ex.ExternalId,
                        ex.Name,
                        ex.BodyPart,
                        ex.Muscle,
                        ex.Equipment,
                        ex.Category,
                        ex.Instructions,
                        gifUrl,
                        thumbUrl)));
            }

            // Deterministic GUID derived from template key so frontend keys stay stable
            var templateGuid = CreateDeterministicGuid(spec.Key);
            result.Add(new RoutineDto(
                Id: templateGuid,
                Name: spec.Name,
                Description: spec.Description,
                DifficultyLevel: spec.Difficulty,
                TargetDay: null,
                Exercises: exercises,
                CreatedAt: DateTimeOffset.UtcNow,
                UpdatedAt: DateTimeOffset.UtcNow,
                IsAiGenerated: false,
                RoutineType: "Stretching",
                IsTemplate: true,
                Purpose: $"{spec.Purpose}|{spec.Key}"
            ));
        }

        return result;
    }

    public async Task<RoutineDto> CloneStretchingTemplateAsync(string templateKey, Guid userId, CancellationToken cancellationToken = default)
    {
        var spec = StretchingTemplates.FirstOrDefault(t =>
            string.Equals(t.Key, templateKey, StringComparison.OrdinalIgnoreCase));
        if (spec == null)
        {
            throw new NotFoundException($"Plantilla de estiramiento '{templateKey}' no encontrada.");
        }

        var allExercises = await _exerciseRepository.GetAllCatalogAsync(cancellationToken);
        var byExternalId = allExercises
            .Where(e => !string.IsNullOrWhiteSpace(e.ExternalId))
            .ToDictionary(e => e.ExternalId, e => e, StringComparer.OrdinalIgnoreCase);

        var routine = new Routine
        {
            UserId = userId,
            Name = spec.Name,
            Description = spec.Description,
            DifficultyLevel = spec.Difficulty,
            RoutineType = "Stretching",
            IsTemplate = false,
            Purpose = spec.Purpose,
            IsAiGenerated = false
        };

        foreach (var item in spec.Items)
        {
            if (!byExternalId.TryGetValue(item.ExternalId, out var ex)) continue;
            routine.RoutineExercises.Add(new RoutineExercise
            {
                ExerciseId = ex.Id,
                Sets = item.Sets,
                Reps = item.HoldSeconds,
                RestTimeInSeconds = item.RestSeconds,
                Weight = 0
            });
        }

        var created = await _routineRepository.AddAsync(routine, cancellationToken);
        return await GetRoutineByIdAsync(created.Id, userId, cancellationToken);
    }

    private async Task<(List<CreateRoutineExerciseDto> Exercises, HashSet<Guid> SeenIds)> ValidateRoutineExercisesAsync(
        IEnumerable<CreateRoutineExerciseDto> exercises,
        CancellationToken cancellationToken)
    {
        var exerciseList = exercises?.ToList() ?? [];
        if (exerciseList.Count == 0)
            return (exerciseList, []);

        var seenIds = new HashSet<Guid>();
        foreach (var ex in exerciseList)
        {
            if (!seenIds.Add(ex.ExerciseId))
                throw new ValidationException($"Duplicate Exercise ID {ex.ExerciseId} in routine.");
        }

        var existingIds = await _exerciseRepository.GetExistingIdsAsync(seenIds, cancellationToken);
        foreach (var ex in exerciseList)
        {
            if (!existingIds.Contains(ex.ExerciseId))
                throw new ValidationException($"Exercise with ID {ex.ExerciseId} does not exist.");
        }

        return (exerciseList, seenIds);
    }

    private async Task PopulateRoutineExercisesAsync(
        Routine routine,
        IEnumerable<CreateRoutineExerciseDto> exercises,
        CancellationToken cancellationToken)
    {
        var (exerciseList, _) = await ValidateRoutineExercisesAsync(exercises, cancellationToken);
        foreach (var ex in exerciseList)
        {
            routine.RoutineExercises.Add(new RoutineExercise
            {
                RoutineId = routine.Id,
                ExerciseId = ex.ExerciseId,
                Sets = ex.Sets,
                Reps = ex.Reps,
                RestTimeInSeconds = ex.RestTimeInSeconds,
                Weight = ex.Weight ?? 0
            });
        }
    }

    private async Task ReconcileRoutineExercisesAsync(
        Routine routine,
        IEnumerable<CreateRoutineExerciseDto> exercises,
        CancellationToken cancellationToken)
    {
        var (exerciseList, seenIds) = await ValidateRoutineExercisesAsync(exercises, cancellationToken);

        var toRemove = routine.RoutineExercises
            .Where(re => !seenIds.Contains(re.ExerciseId))
            .ToList();
        foreach (var removed in toRemove)
        {
            routine.RoutineExercises.Remove(removed);
        }

        var existingByExerciseId = routine.RoutineExercises.ToDictionary(re => re.ExerciseId);
        foreach (var ex in exerciseList)
        {
            if (existingByExerciseId.TryGetValue(ex.ExerciseId, out var existing))
            {
                existing.Sets = ex.Sets;
                existing.Reps = ex.Reps;
                existing.RestTimeInSeconds = ex.RestTimeInSeconds;
                existing.Weight = ex.Weight ?? 0;
            }
            else
            {
                routine.RoutineExercises.Add(new RoutineExercise
                {
                    RoutineId = routine.Id,
                    ExerciseId = ex.ExerciseId,
                    Sets = ex.Sets,
                    Reps = ex.Reps,
                    RestTimeInSeconds = ex.RestTimeInSeconds,
                    Weight = ex.Weight ?? 0
                });
            }
        }
    }

    private async Task<string?> GetCachedFileUrlAsync(string? key, Dictionary<string, string?> cache)
    {
        if (string.IsNullOrEmpty(key))
            return null;

        if (cache.TryGetValue(key, out var cached))
            return cached;

        var url = await _storageService.GetFileUrlAsync(key);
        cache[key] = url;
        return url;
    }

    private static Guid CreateDeterministicGuid(string key)
    {
        var bytes = System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes($"nexodus-stretch-{key}"));
        return new Guid(bytes);
    }
}
