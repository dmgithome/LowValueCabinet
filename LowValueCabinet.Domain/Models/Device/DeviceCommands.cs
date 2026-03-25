using System.Text.Json.Serialization;

namespace LowValueCabinet.Domain.Models.Device;

/// <summary>
/// 货位信息命令（发送到 MQTT）
/// </summary>
public class WeightInfoCommand
{
    /// <summary>
    /// 消息类型
    /// </summary>
    [JsonPropertyName("msgType")]
    public string MsgType { get; set; } = "setWeightInfo";

    /// <summary>
    /// 商品编码
    /// </summary>
    [JsonPropertyName("subCode")]
    public string? SubCode { get; set; }

    /// <summary>
    /// 商品名称
    /// </summary>
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    /// <summary>
    /// 规格型号
    /// </summary>
    [JsonPropertyName("type")]
    public string? Type { get; set; }

    /// <summary>
    /// 偏移量
    /// </summary>
    [JsonPropertyName("offset")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public decimal Offset { get; set; }

    /// <summary>
    /// 比例系数
    /// </summary>
    [JsonPropertyName("scale")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public decimal Scale { get; set; }

    /// <summary>
    /// 单位重量（克）
    /// </summary>
    [JsonPropertyName("unitWeight")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public decimal UnitWeight { get; set; }

    /// <summary>
    /// 传感器 ID
    /// </summary>
    [JsonPropertyName("sensorid")]
    public string? SensorId { get; set; }

    /// <summary>
    /// 预警线
    /// </summary>
    [JsonPropertyName("warnlimit")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int WarnLimit { get; set; }

    /// <summary>
    /// 传感器阈值
    /// </summary>
    [JsonPropertyName("sensorThreshold")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int SensorThreshold { get; set; }

    /// <summary>
    /// 广播地址
    /// </summary>
    [JsonPropertyName("broadcastAddress")]
    public string? BroadcastAddress { get; set; }

    /// <summary>
    /// 货位名称
    /// </summary>
    [JsonPropertyName("weightName")]
    public string? WeightName { get; set; }

    /// <summary>
    /// 二维码 URL
    /// </summary>
    [JsonPropertyName("qrcodeURL")]
    public string? QrcodeUrl { get; set; }

    /// <summary>
    /// 显示页面
    /// </summary>
    [JsonPropertyName("page")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Page { get; set; }

    /// <summary>
    /// 货柜 MAC 地址
    /// </summary>
    [JsonPropertyName("cabinetMac")]
    public string? CabinetMac { get; set; }
}

/// <summary>
/// 显示画面切换命令
/// </summary>
public class ScreenSwitchCommand
{
    /// <summary>
    /// 消息类型
    /// </summary>
    [JsonPropertyName("msgType")]
    public string MsgType { get; set; } = "setWeightInfo";

    /// <summary>
    /// 货柜 MAC 地址
    /// </summary>
    [JsonPropertyName("cabinetMac")]
    public string? CabinetMac { get; set; }

    /// <summary>
    /// 传感器 ID（整柜切换时固定 broadcast）
    /// </summary>
    [JsonPropertyName("sensorid")]
    public string? SensorId { get; set; }

    /// <summary>
    /// 显示页面
    /// 0=常规显示界面，1=参数显示界面
    /// </summary>
    [JsonPropertyName("page")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int Page { get; set; }
}

/// <summary>
/// 背光控制命令
/// </summary>
public class BackLightCommand
{
    /// <summary>
    /// 消息类型
    /// </summary>
    [JsonPropertyName("msgType")]
    public string MsgType { get; set; } = "setWeightInfo";

    /// <summary>
    /// 货柜 MAC 地址
    /// </summary>
    [JsonPropertyName("cabinetMac")]
    public string? CabinetMac { get; set; }

    /// <summary>
    /// 传感器 ID（背光控制固定使用 broadcast）
    /// </summary>
    [JsonPropertyName("sensorid")]
    public string SensorId { get; set; } = "broadcast";

    /// <summary>
    /// 背光模式（true=开，false=关）
    /// </summary>
    [JsonPropertyName("backLightMode")]
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public bool BackLightMode { get; set; }
}

/// <summary>
/// 重启命令
/// </summary>
public class RebootCommand
{
    /// <summary>
    /// 消息类型
    /// </summary>
    [JsonPropertyName("msgType")]
    public string MsgType { get; set; } = "meshNodeReboot";

    /// <summary>
    /// 货柜 MAC 地址
    /// </summary>
    [JsonPropertyName("cabinetMac")]
    public string? CabinetMac { get; set; }

    /// <summary>
    /// 传感器 ID（重启单个货位时使用）
    /// </summary>
    [JsonPropertyName("sensorid")]
    public string? SensorId { get; set; }
}
