namespace Backend.Application.Common;

public class ApiResponse<T>
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public T? Data { get; set; }
    public List<string>? Errors { get; set; }

    public static ApiResponse<T> Ok(T data, string message = "Thao tác thành công") =>
        new() { Success = true, Message = message, Data = data };

    public static ApiResponse<T> Fail(string message, List<string>? errors = null) =>
        new() { Success = false, Message = message, Errors = errors };

    // Lỗi có kèm dữ liệu cho người dùng xử lý tiếp (ví dụ 409 Xuất hồ sơ đợt: danh sách đề tài chưa xác nhận).
    public static ApiResponse<T> FailWithData(string message, T data) =>
        new() { Success = false, Message = message, Data = data };
}
