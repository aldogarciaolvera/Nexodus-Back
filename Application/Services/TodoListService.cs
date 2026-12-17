using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nexodus_Back.Application.DTOs.TodoList;
using Nexodus_Back.Application.Interfaces;
using Nexodus_Back.Core.Entities;
using Nexodus_Back.Core.Exceptions;
using Nexodus_Back.Core.Interfaces;

namespace Nexodus_Back.Application.Services;

public class TodoListService(ITodoListRepository repository) : ITodoListService
{
    private readonly ITodoListRepository _repository = repository ?? throw new ArgumentNullException(nameof(repository));

    public async Task<TodoListDto> CreateAsync(Guid userId, CreateTodoListRequest request, CancellationToken cancellationToken = default)
    {
        var todo = new TodoList
        {
            UserId = userId,
            Task = request.Task,
            Subtitle = request.Subtitle,
            Tag = request.Tag,
            Urgent = request.Urgent,
            NotificationsEnabled = request.NotificationsEnabled,
            NotificationTime = request.NotificationTime,
            DueDate = request.DueDate.HasValue ? EnsureUtc(request.DueDate.Value) : null,
            IsHabit = request.IsHabit,
            Frequency = request.Frequency,
            CustomDays = request.CustomDays,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _repository.CreateAsync(todo, cancellationToken);
        return MapToDto(todo);
    }

    public async Task<IEnumerable<TodoListDto>> GetAllByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var todos = await _repository.GetAllByUserIdAsync(userId, cancellationToken);
        
        // Recalcular IsCompleted para hábitos basados en LastCompletedAt
        var dtos = todos.Select(t =>
        {
            if (t.IsHabit && t.LastCompletedAt.HasValue)
            {
                // Si la última vez que se completó fue hoy, IsCompleted = true
                t.IsCompleted = t.LastCompletedAt.Value.Date == DateTime.UtcNow.Date;
            }
            return MapToDto(t);
        });

        return dtos;
    }

    public async Task<TodoListDto> GetByIdAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var todo = await _repository.GetByIdAsync(userId, id, cancellationToken);
        if (todo == null)
        {
            throw new NotFoundException($"La tarea o hábito con Id '{id}' no fue encontrado.");
        }

        if (todo.IsHabit && todo.LastCompletedAt.HasValue)
        {
            todo.IsCompleted = todo.LastCompletedAt.Value.Date == DateTime.UtcNow.Date;
        }

        return MapToDto(todo);
    }

    public async Task<TodoListDto> UpdateAsync(Guid userId, Guid id, UpdateTodoListRequest request, CancellationToken cancellationToken = default)
    {
        var todo = await _repository.GetByIdAsync(userId, id, cancellationToken);
        if (todo == null)
        {
            throw new NotFoundException($"La tarea o hábito con Id '{id}' no fue encontrado.");
        }

        todo.Task = request.Task;
        todo.Subtitle = request.Subtitle;
        todo.Tag = request.Tag;
        todo.Urgent = request.Urgent;
        todo.NotificationsEnabled = request.NotificationsEnabled;
        todo.NotificationTime = request.NotificationTime;
        todo.IsCompleted = request.IsCompleted;
        todo.DueDate = request.DueDate.HasValue ? EnsureUtc(request.DueDate.Value) : null;
        todo.IsHabit = request.IsHabit;
        todo.Frequency = request.Frequency;
        todo.CustomDays = request.CustomDays;

        await _repository.UpdateAsync(todo, cancellationToken);
        return MapToDto(todo);
    }

    public async Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var todo = await _repository.GetByIdAsync(userId, id, cancellationToken);
        if (todo == null)
        {
            throw new NotFoundException($"La tarea o hábito con Id '{id}' no fue encontrado.");
        }

        await _repository.DeleteAsync(todo, cancellationToken);
    }

    public async Task<TodoListDto> MarkAsCompletedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var todo = await _repository.GetByIdAsync(userId, id, cancellationToken);
        if (todo == null)
        {
            throw new NotFoundException($"La tarea o hábito con Id '{id}' no fue encontrado.");
        }

        if (todo.IsHabit)
        {
            var now = DateTime.UtcNow;
            
            // Si ya se completó hoy, no hacer nada o lanzar error
            if (todo.LastCompletedAt.HasValue && todo.LastCompletedAt.Value.Date == now.Date)
            {
                throw new ConflictException("Este hábito ya fue completado hoy.");
            }

            // Reset streak if a Daily habit missed yesterday before today's completion.
            if (string.Equals(todo.Frequency, "Daily", StringComparison.OrdinalIgnoreCase) &&
                todo.LastCompletedAt.HasValue &&
                todo.LastCompletedAt.Value.Date < now.Date.AddDays(-1))
            {
                todo.CurrentStreak = 1;
            }
            else
            {
                todo.CurrentStreak += 1;
            }

            if (todo.CurrentStreak > todo.HighestStreak)
            {
                todo.HighestStreak = todo.CurrentStreak;
            }

            todo.PreviousCompletedAt = todo.LastCompletedAt;
            todo.LastCompletedAt = now;
            todo.IsCompleted = true; // Reflejar en la base de datos (opcional si es dinámico)
        }
        else
        {
            // Tarea normal
            todo.IsCompleted = true;
        }

        await _repository.UpdateAsync(todo, cancellationToken);
        return MapToDto(todo);
    }

    public async Task<TodoListDto> MarkAsUncompletedAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var todo = await _repository.GetByIdAsync(userId, id, cancellationToken);
        if (todo == null)
        {
            throw new NotFoundException($"La tarea o hábito con Id '{id}' no fue encontrado.");
        }

        if (todo.IsHabit)
        {
            var now = DateTime.UtcNow;
            
            // Solo permitir desmarcar si fue completado hoy
            if (todo.LastCompletedAt.HasValue && todo.LastCompletedAt.Value.Date == now.Date)
            {
                if (todo.CurrentStreak > 0)
                {
                    todo.CurrentStreak--;
                }

                // Restaurar la fecha en que se completó previamente
                todo.LastCompletedAt = todo.PreviousCompletedAt;

                todo.IsCompleted = false;
            }
            else
            {
                throw new ConflictException("Este hábito no ha sido completado hoy.");
            }
        }
        else
        {
            // Tarea normal
            todo.IsCompleted = false;
        }

        await _repository.UpdateAsync(todo, cancellationToken);
        return MapToDto(todo);
    }

    private static DateTime EnsureUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };

    private static TodoListDto MapToDto(TodoList todo)
    {
        return new TodoListDto
        {
            Id = todo.Id,
            Task = todo.Task,
            Subtitle = todo.Subtitle,
            Tag = todo.Tag,
            Urgent = todo.Urgent,
            NotificationsEnabled = todo.NotificationsEnabled,
            NotificationTime = todo.NotificationTime,
            IsCompleted = todo.IsCompleted,
            DueDate = todo.DueDate,
            IsHabit = todo.IsHabit,
            Frequency = todo.Frequency,
            CustomDays = todo.CustomDays,
            CurrentStreak = todo.CurrentStreak,
            HighestStreak = todo.HighestStreak,
            LastCompletedAt = todo.LastCompletedAt,
            PreviousCompletedAt = todo.PreviousCompletedAt,
            CreatedAt = todo.CreatedAt,
            UpdatedAt = todo.UpdatedAt
        };
    }
}
