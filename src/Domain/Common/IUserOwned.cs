namespace AppEng.Domain.Common;

/// <summary>
/// Dữ liệu riêng của một user. Infrastructure tự gán <see cref="UserId"/> khi thêm mới
/// và lọc mọi truy vấn theo user đang đăng nhập (global query filter).
/// </summary>
public interface IUserOwned
{
    string UserId { get; set; }
}

/// <summary>Entity có thời điểm tạo / sửa, được gán tự động khi lưu.</summary>
public interface ITimestamped
{
    DateTimeOffset Created { get; set; }

    DateTimeOffset LastModified { get; set; }
}
