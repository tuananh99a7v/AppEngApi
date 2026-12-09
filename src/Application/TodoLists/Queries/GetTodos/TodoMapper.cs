using AppEng.Domain.Entities;
using Riok.Mapperly.Abstractions;

namespace AppEng.Application.TodoLists.Queries.GetTodos;

/// <summary>
/// Mapperly sinh code map lúc build. RequiredMappingStrategy.Target: mọi property của DTO
/// phải được map (thiếu là lỗi build), còn property thừa ở entity thì bỏ qua.
/// </summary>
[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public static partial class TodoMapper
{
    /// <summary>Projection cho EF Core (dịch sang SQL, chỉ SELECT các cột cần).</summary>
    public static partial IQueryable<TodoListDto> ProjectToDto(this IQueryable<TodoList> query);

    [MapProperty("Colour.Code", nameof(TodoListDto.Colour))]
    public static partial TodoListDto ToDto(this TodoList source);

    public static partial TodoItemDto ToDto(this TodoItem source);
}
