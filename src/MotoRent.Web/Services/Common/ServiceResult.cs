namespace MotoRent.Web.Services.Common;

public class ServiceResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public string? ErrorCode { get; init; }

    public static ServiceResult Ok(string message = "Thao tác thành công.") =>
        new() { Success = true, Message = message };

    public static ServiceResult Fail(string message, string? errorCode = null) =>
        new() { Success = false, Message = message, ErrorCode = errorCode };
}

public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; init; }

    public static ServiceResult<T> Ok(T data, string message = "Thao tác thành công.") =>
        new() { Success = true, Data = data, Message = message };

    public new static ServiceResult<T> Fail(string message, string? errorCode = null) =>
        new() { Success = false, Message = message, ErrorCode = errorCode };
}
