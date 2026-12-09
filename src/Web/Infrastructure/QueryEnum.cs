using FluentValidation.Results;
using ValidationException = AppEng.Application.Common.Exceptions.ValidationException;

namespace AppEng.Web.Infrastructure;

/// <summary>
/// Đọc enum từ query string không phân biệt hoa thường ("new", "New", "NEW"),
/// khớp với cách enum được trả về trong JSON (camelCase). Sai giá trị ⇒ 400.
/// </summary>
public static class QueryEnum
{
    public static T? Parse<T>(string? value, string parameterName) where T : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value)) return null;

        if (Enum.TryParse<T>(value, ignoreCase: true, out var result) && Enum.IsDefined(result) && !int.TryParse(value, out _))
        {
            return result;
        }

        var allowed = string.Join(", ", Enum.GetNames<T>().Select(n => char.ToLowerInvariant(n[0]) + n[1..]));
        throw new ValidationException([new ValidationFailure(parameterName, $"'{value}' không hợp lệ. Giá trị cho phép: {allowed}.")]);
    }
}
