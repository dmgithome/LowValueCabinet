using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace LowValueCabinet.Infrastructure.Services;

public static class NodeIdentityHelper
{
    /// <summary>
    /// 将指定 IPv4 对应网卡的 MAC 规范化为 NodeId（大写 12 位十六进制，无分隔符）。
    /// 返回 null 表示未找到对应网卡或 MAC 不可用。
    /// </summary>
    public static string? GetNodeIdFromLocalIpv4(string? ipv4)
    {
        if (string.IsNullOrWhiteSpace(ipv4))
            return null;

        if (!IPAddress.TryParse(ipv4, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork)
            return null;

        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up)
                continue;
            if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                continue;

            var ipProps = ni.GetIPProperties();
            foreach (var ua in ipProps.UnicastAddresses)
            {
                if (ua.Address.AddressFamily != AddressFamily.InterNetwork)
                    continue;
                if (!ua.Address.Equals(ip))
                    continue;

                var mac = ni.GetPhysicalAddress().GetAddressBytes();
                if (mac.Length == 0)
                    return null;

                return string.Concat(mac.Select(b => b.ToString("X2")));
            }
        }

        return null;
    }

    public static IReadOnlyList<LocalIpv4NodeOption> GetLocalIpv4NodeOptions()
    {
        var result = new List<LocalIpv4NodeOption>();

        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up)
                continue;
            if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                continue;

            var macBytes = ni.GetPhysicalAddress().GetAddressBytes();
            if (macBytes.Length == 0)
                continue;

            var nodeId = string.Concat(macBytes.Select(b => b.ToString("X2")));

            foreach (var ua in ni.GetIPProperties().UnicastAddresses)
            {
                if (ua.Address.AddressFamily != AddressFamily.InterNetwork)
                    continue;

                var ip = ua.Address.ToString();
                if (ip.StartsWith("169.254", StringComparison.OrdinalIgnoreCase))
                    continue;

                result.Add(new LocalIpv4NodeOption(ip, nodeId, ni.Name));
            }
        }

        // 优先把更常用的网卡排在前面：Ethernet > WiFi > others
        return result
            .DistinctBy(x => x.Ip)
            .OrderByDescending(x => x.InterfaceName.Contains("eth", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(x => x.InterfaceName.Contains("en", StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(x => x.InterfaceName.Contains("wl", StringComparison.OrdinalIgnoreCase))
            .ThenBy(x => x.Ip, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}

public sealed record LocalIpv4NodeOption(string Ip, string NodeId, string InterfaceName);
