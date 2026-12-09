using AppEng.Application.TodoLists.Queries.GetTodos;
using AppEng.Domain.Entities;
using AppEng.Domain.Enums;
using AppEng.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace AppEng.Application.UnitTests.Common.Mappings;

// Mapperly kiểm tra cấu hình mapping lúc build, nên test chỉ cần xác nhận giá trị map ra đúng.
public class MappingTests
{
    private static TodoList CreateList()
    {
        var list = new TodoList { Id = 1, Title = "Shopping", Colour = Colour.Blue };
        list.Items.Add(new TodoItem { Id = 10, ListId = 1, Title = "Milk", Note = "2L", Priority = PriorityLevel.High, Done = true });
        return list;
    }

    [Test]
    public void ShouldMapTodoListToDto()
    {
        var dto = CreateList().ToDto();

        dto.Id.ShouldBe(1);
        dto.Title.ShouldBe("Shopping");
        dto.Colour.ShouldBe(Colour.Blue.Code);
        dto.Items.Count.ShouldBe(1);
    }

    [Test]
    public void ShouldMapTodoItemToDto()
    {
        var dto = CreateList().Items.Single().ToDto();

        dto.Id.ShouldBe(10);
        dto.ListId.ShouldBe(1);
        dto.Title.ShouldBe("Milk");
        dto.Note.ShouldBe("2L");
        dto.Done.ShouldBeTrue();
        dto.Priority.ShouldBe((int)PriorityLevel.High);
    }

    [Test]
    public void ShouldProjectQueryable()
    {
        var result = new[] { CreateList() }.AsQueryable().ProjectToDto().Single();

        result.Colour.ShouldBe(Colour.Blue.Code);
        result.Items.Single().Priority.ShouldBe((int)PriorityLevel.High);
    }
}
