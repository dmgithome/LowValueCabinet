using System.Text.RegularExpressions;

namespace LowValueCabinet.Application.Common;

public static class TextRules
{
    private static readonly Regex MacRegex = new("^([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}$", RegexOptions.Compiled);
    private static readonly Regex SafeNameRegex = new("^[\u4e00-\u9fffA-Za-z0-9 _:\\-]{1,32}$", RegexOptions.Compiled);

    public static bool TryNormalizeMac(string? input, out string? normalized)
    {
        normalized = null;

        if (string.IsNullOrWhiteSpace(input))
        {
            return true;
        }

        var value = input.Trim().ToUpperInvariant();
        if (!MacRegex.IsMatch(value))
        {
            return false;
        }

        normalized = value;
        return true;
    }

    public static string NormalizeWeightName(string? input, string? sensorId)
    {
        var value = input?.Trim();
        if (string.IsNullOrWhiteSpace(value) || !SafeNameRegex.IsMatch(value))
        {
            return DefaultWeightName(sensorId);
        }

        return value;
    }

    public static string? NormalizeOptionalName(string? input)
    {
        var value = input?.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return SafeNameRegex.IsMatch(value) ? value : null;
    }

    private static string DefaultWeightName(string? sensorId)
    {
        if (!string.IsNullOrWhiteSpace(sensorId))
        {
            // 标准 MAC：取后两段，避免把冒号带进名称
            if (MacRegex.IsMatch(sensorId))
            {
                var parts = sensorId.Split(':', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2)
                {
                    return $"货位-{parts[^2]}{parts[^1]}";
                }
            }

            // 兜底：取最后 4 个字符
            if (sensorId.Length >= 4)
            {
                return $"货位-{sensorId[^4..]}";
            }
        }

        return "未命名";
    }
}
