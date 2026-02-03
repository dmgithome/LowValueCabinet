namespace LowValueCabinet.Application.Common;

/// <summary>
/// 商品编码规则（空位/解绑识别）
/// </summary>
public static class SubCodeRules
{
    public const string EmptySubCode = "000-000";

    public static bool IsEmpty(string? subCode)
    {
        return string.IsNullOrWhiteSpace(subCode) || subCode == EmptySubCode;
    }

    public static string? Normalize(string? subCode)
    {
        if (IsEmpty(subCode))
        {
            return null;
        }

        return subCode!.Trim();
    }
}
