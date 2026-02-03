namespace LowValueCabinet.Application.Common;

/// <summary>
/// 数据库连接配置
/// </summary>
public class ConnectionStringsOptions
{
    public const string SectionName = "ConnectionStrings";

    public string DefaultConnection { get; set; } = string.Empty;
}

/// <summary>
/// MQTT 配置
/// </summary>
public class MqttOptions
{
    public const string SectionName = "Mqtt";

    public int Port { get; set; } = 1883;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
}

/// <summary>
/// SPD 集成配置
/// </summary>
public class SpdOptions
{
    public const string SectionName = "Spd";

    /// <summary>
    /// SPD 基础地址（如 http://192.168.143.34:9061）
    /// </summary>
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// 同步间隔（分钟）
    /// </summary>
    public int SyncIntervalMinutes { get; set; } = 60;

    /// <summary>
    /// 是否启用 SPD 集成
    /// </summary>
    public bool Enabled { get; set; } = false;

    // ========================================
    // 接口路径（默认值，用户无需配置）
    // ========================================

    /// <summary>
    /// 商品字典接口路径
    /// </summary>
    public string GoodsPath { get; set; } = "/admin/foreign/sub/listGoods";

    /// <summary>
    /// 仓库列表接口路径
    /// </summary>
    public string RepositoryPath { get; set; } = "/admin/foreign/repository/getAllRepositoryTree";

    /// <summary>
    /// 科室申领接口路径
    /// </summary>
    public string SubmitOrderPath { get; set; } = "/admin/foreign/apply/add";

    /// <summary>
    /// 绑定仓库接口路径
    /// </summary>
    public string BindRepositoryPath { get; set; } = "/admin/foreign/bd/add";

    /// <summary>
    /// 解绑仓库接口路径
    /// </summary>
    public string UnbindRepositoryPath { get; set; } = "/admin/foreign/bd/un/bind";

    /// <summary>
    /// 登录接口路径
    /// </summary>
    public string LoginPath { get; set; } = "/admin/login";

    /// <summary>
    /// 库存查询接口路径
    /// </summary>
    public string QueryStockPath { get; set; } = "/admin/SPD/Device/HighCost/QueryStock";

    // ========================================
    // 计算属性：完整 URL
    // ========================================

    public string GoodsUrl => string.IsNullOrEmpty(BaseUrl) ? string.Empty : $"{BaseUrl.TrimEnd('/')}{GoodsPath}";
    public string RepositoryUrl => string.IsNullOrEmpty(BaseUrl) ? string.Empty : $"{BaseUrl.TrimEnd('/')}{RepositoryPath}";
    public string SubmitOrderUrl => string.IsNullOrEmpty(BaseUrl) ? string.Empty : $"{BaseUrl.TrimEnd('/')}{SubmitOrderPath}";
    public string BindRepositoryUrl => string.IsNullOrEmpty(BaseUrl) ? string.Empty : $"{BaseUrl.TrimEnd('/')}{BindRepositoryPath}";
    public string UnbindRepositoryUrl => string.IsNullOrEmpty(BaseUrl) ? string.Empty : $"{BaseUrl.TrimEnd('/')}{UnbindRepositoryPath}";
    public string LoginUrl => string.IsNullOrEmpty(BaseUrl) ? string.Empty : $"{BaseUrl.TrimEnd('/')}{LoginPath}";
    public string QueryStockUrl => string.IsNullOrEmpty(BaseUrl) ? string.Empty : $"{BaseUrl.TrimEnd('/')}{QueryStockPath}";
}

/// <summary>
/// 中心库上报配置
/// </summary>
public class CentralDbOptions
{
    public const string SectionName = "CentralDb";

    public string ReportUrl { get; set; } = string.Empty;
    public int ReportIntervalMinutes { get; set; } = 5;
    public bool Enabled { get; set; } = false;
}

/// <summary>
/// 中央 MQTT Broker 配置（用于多工控机路由）
/// </summary>
public class CentralBrokerOptions
{
    public const string SectionName = "CentralBroker";

    public bool Enabled { get; set; } = false;
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 1883;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string LocalHostIp { get; set; } = string.Empty;
    public string LocalHostName { get; set; } = string.Empty;
    public string RegisterApiUrl { get; set; } = string.Empty;
    public string SyncApiUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public int SyncIntervalSeconds { get; set; } = 60;
    public int ReconnectIntervalSeconds { get; set; } = 5;
}

/// <summary>
/// 定时任务配置
/// </summary>
public class JobsOptions
{
    public const string SectionName = "Jobs";

    /// <summary>
    /// 自动申领检查间隔（分钟）
    /// </summary>
    public int AutoApplyCheckIntervalMinutes { get; set; } = 5;

    /// <summary>
    /// 连接状态检查是否启用
    /// </summary>
    public bool ConnectStateCheckEnabled { get; set; } = true;

    /// <summary>
    /// 连接状态检查间隔（分钟）
    /// </summary>
    public int ConnectStateCheckIntervalMinutes { get; set; } = 240;

    /// <summary>
    /// 补货检测延迟（秒）
    /// </summary>
    public int ReplenishDetectDelaySeconds { get; set; } = 30;

    /// <summary>
    /// 库存变化处理延迟（秒，防抖窗口）
    /// </summary>
    public int GoodsNumChangedDelaySeconds { get; set; } = 5;
}

/// <summary>
/// 中央监控/心跳上报配置（用于统一设备监控）
/// </summary>
public class CentralMonitoringOptions
{
    public const string SectionName = "CentralMonitoring";

    /// <summary>
    /// 是否启用心跳上报（仅在 MqttSettings.CentralEnabled=true 时生效）
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// 心跳上报间隔（秒）
    /// </summary>
    public int HeartbeatIntervalSeconds { get; set; } = 30;

    /// <summary>
    /// 设备离线判定阈值（秒）：超过该阈值未收到设备消息则视为离线
    /// </summary>
    public int DeviceOnlineTimeoutSeconds { get; set; } = 120;
}
