namespace LowValueCabinet.Domain.Common;

/// <summary>
/// 通用操作结果
/// </summary>
public class Result
{
    public bool IsSuccess { get; protected set; }
    public string? ErrorMessage { get; protected set; }
    public string? ErrorCode { get; protected set; }

    protected Result(bool isSuccess, string? errorMessage = null, string? errorCode = null)
    {
        IsSuccess = isSuccess;
        ErrorMessage = errorMessage;
        ErrorCode = errorCode;
    }

    public static Result Success() => new(true);

    public static Result Failure(string errorMessage, string? errorCode = null)
        => new(false, errorMessage, errorCode);

    public static Result<T> Success<T>(T data) => Result<T>.Success(data);

    public static Result<T> Failure<T>(string errorMessage, string? errorCode = null)
        => Result<T>.Failure(errorMessage, errorCode);
}

/// <summary>
/// 带数据的通用操作结果
/// </summary>
public class Result<T> : Result
{
    public T? Data { get; private set; }

    private Result(bool isSuccess, T? data, string? errorMessage = null, string? errorCode = null)
        : base(isSuccess, errorMessage, errorCode)
    {
        Data = data;
    }

    public static Result<T> Success(T data) => new(true, data);

    public new static Result<T> Failure(string errorMessage, string? errorCode = null)
        => new(false, default, errorMessage, errorCode);
}
