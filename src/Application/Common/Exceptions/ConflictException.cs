namespace AppEng.Application.Common.Exceptions;

/// <summary>Dữ liệu bị trùng (HTTP 409).</summary>
public class ConflictException(string message) : Exception(message);
