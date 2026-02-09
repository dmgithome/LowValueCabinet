namespace LowValueCabinet.Domain.Entities.Settings;

/// <summary>
/// 系统配置
/// </summary>
public class SystemConfig
{
    public int Id { get; set; }

    /// <summary>
    /// 配置键
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// 布尔值
    /// </summary>
    public bool? BoolValue { get; set; }

    /// <summary>
    /// 字符串值
    /// </summary>
    public string? StringValue { get; set; }

    /// <summary>
    /// 数值
    /// </summary>
    public decimal? NumberValue { get; set; }

    /// <summary>
    /// JSON 值
    /// </summary>
    public string? JsonValue { get; set; }

    /// <summary>
    /// 描述
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

/// <summary>
/// 背光设置
/// </summary>
public class SetBackLight
{
    public int Id { get; set; }

    /// <summary>
    /// 是否启用定时背光
    /// </summary>
    public bool IsStartUp { get; set; }

    /// <summary>
    /// 开始时间（如 "08:00"）
    /// </summary>
    public string? StartTime { get; set; }

    /// <summary>
    /// 结束时间（如 "18:00"）
    /// </summary>
    public string? EndTime { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

/// <summary>
/// SPD 同步时间间隔设置
/// </summary>
public class SetSPDSyncTimeInterval
{
    public int Id { get; set; }

    /// <summary>
    /// 是否启用
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// 同步间隔（分钟）
    /// </summary>
    public int IntervalMinutes { get; set; } = 60;

    /// <summary>
    /// 最后同步时间
    /// </summary>
    public DateTime? LastSyncTime { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

/// <summary>
/// 自动申领设置
/// </summary>
public class SetAutoApplication
{
    public int Id { get; set; }

    /// <summary>
    /// 是否启用全局预警
    /// </summary>
    public bool GlobalWarningEnabled { get; set; } = true;

    /// <summary>
    /// 是否启用自动申领
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// 触发模式（0=预警线触发，1=时间触发，2=预警线+时间 AND）
    /// </summary>
    public int TriggerMode { get; set; }

    /// <summary>
    /// 时间模式（已废弃：兼容历史字段）
    /// </summary>
    public int TimeMode { get; set; }

    /// <summary>
    /// 间隔分钟数（已废弃：兼容历史字段）
    /// </summary>
    public int IntervalMinutes { get; set; } = 30;

    /// <summary>
    /// 执行时间点（TimeMode=1 时使用，如 "09:00,14:00"）
    /// </summary>
    public string? ExecuteTimePoints { get; set; }

    /// <summary>
    /// 执行星期（TimeMode=2 时使用，如 "1,3,5" 表示周一三五）
    /// </summary>
    public string? ExecuteWeekDays { get; set; }

    /// <summary>
    /// 未补货前是否阻止重复触发（默认开启）
    /// </summary>
    public bool BlockRetriggerUntilReplenished { get; set; } = true;

    /// <summary>
    /// 最后执行时间
    /// </summary>
    public DateTime? LastExecuteTime { get; set; }

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>
    /// 更新时间
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

/// <summary>
/// MQTT 配置（本地 + 中央 Broker）
/// </summary>
public class MqttSettings
{
    public int Id { get; set; }

    // ========== 本地 MQTT Broker（固定配置，不再由用户设置） ==========
    /// <summary>
    /// 本地 MQTT 是否启用（默认启用）
    /// </summary>
    public bool LocalEnabled { get; set; } = true;

    /// <summary>
    /// 本地 MQTT 端口（固定 1883）
    /// </summary>
    public int LocalPort { get; set; } = 1883;

    /// <summary>
    /// [已废弃] 本地 MQTT 用户名，不再使用
    /// </summary>
    [Obsolete("本地 MQTT 不再需要认证")]
    public string? LocalUsername { get; set; }

    /// <summary>
    /// [已废弃] 本地 MQTT 密码，不再使用
    /// </summary>
    [Obsolete("本地 MQTT 不再需要认证")]
    public string? LocalPassword { get; set; }

    // ========== 中央 Broker ==========
    /// <summary>
    /// 是否启用中央路由模式
    /// </summary>
    public bool CentralEnabled { get; set; } = false;

    /// <summary>
    /// 中央 Broker 地址（IP 或域名）
    /// </summary>
    public string? CentralHost { get; set; }

    /// <summary>
    /// 中央 Broker MQTT 端口
    /// </summary>
    public int CentralPort { get; set; } = 1883;

    /// <summary>
    /// 中央 Broker 用户名（可选）
    /// </summary>
    public string? CentralUsername { get; set; }

    /// <summary>
    /// 中央 Broker 密码（可选）
    /// </summary>
    public string? CentralPassword { get; set; }

    /// <summary>
    /// 本机 IP（自动获取或手动指定）
    /// </summary>
    public string? LocalHostIp { get; set; }

    /// <summary>
    /// 本机名称（从货柜组选择）
    /// </summary>
    public string? LocalHostName { get; set; }

    /// <summary>
    /// 中央路由注册 API 完整地址（可选；留空则按 CentralHost 默认推导）
    /// </summary>
    public string? RegisterApiUrl { get; set; }

    /// <summary>
    /// 中央路由同步 API 完整地址（可选；留空则按 CentralHost 默认推导）
    /// </summary>
    public string? SyncApiUrl { get; set; }

    /// <summary>
    /// [已废弃] API Key，现在免认证
    /// </summary>
    [Obsolete("内网环境免认证，不再需要 API Key")]
    public string? ApiKey { get; set; }

    /// <summary>
    /// 路由表同步间隔（秒）
    /// </summary>
    public int SyncIntervalSeconds { get; set; } = 60;

    /// <summary>
    /// 断线重连间隔（秒）
    /// </summary>
    public int ReconnectIntervalSeconds { get; set; } = 5;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;

    // ========== 计算属性 ==========
    /// <summary>
    /// 注册 API 完整地址（自动计算）
    /// </summary>
    public string? ComputedRegisterApiUrl
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(RegisterApiUrl))
                return RegisterApiUrl;

            if (string.IsNullOrWhiteSpace(CentralHost))
                return null;

            // 默认：中央路由 HTTP API 端口 5001（MQTT 端口仍由 CentralPort 配置）
            return $"http://{CentralHost}:5001/api/routes/register";
        }
    }

    /// <summary>
    /// 同步 API 完整地址（自动计算）
    /// </summary>
    public string? ComputedSyncApiUrl
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(SyncApiUrl))
                return SyncApiUrl;

            if (string.IsNullOrWhiteSpace(CentralHost))
                return null;

            return $"http://{CentralHost}:5001/api/routes/sync";
        }
    }
}
