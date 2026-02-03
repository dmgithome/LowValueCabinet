# 低值货架 MQTT 协议（上行/下行）

> 口径：**以旧项目 `lvcabinetWeb` 协议为准**，并标注在当前重构项目 `LowValueCabinet` 中的实现状态。
>
> - 旧项目参考：`/Users/dm/code/lvcabinetWeb`
> - 新项目参考：`/Users/dm/code/LowValueCabinet`

---

## 1. 连接与鉴权

### 1.1 MQTT Broker

- 端口：`1883`
  - 旧项目：`lvcabinetWeb/Program.cs:27-52`
  - 新项目：`LowValueCabinet.Web/appsettings.json:14-19`、`LowValueCabinet.Infrastructure/Services/MqttService.cs:52-55`

### 1.2 账号密码

- `lvtest / lvtest131`
  - 旧项目：`lvcabinetWeb/Program.cs:38-46`
  - 新项目：`LowValueCabinet.Web/appsettings.json:14-19`、`LowValueCabinet.Infrastructure/Services/MqttService.cs:60-68`

### 1.3 WebSocket（仅旧项目）

旧项目前端页面通过 mqtt.js 走 WebSocket：
- MQTT WebSocket endpoint：`/mqtt`
  - 证据：`lvcabinetWeb/Startup.cs:229`

新项目当前未实现 mqtt.js 的 WebSocket 接入页面（仓库内未检索到 `mqtt.connect`）。

---

## 2. Topic 总览（按方向）

> 说明：
> - **上行**：设备/节点 → 本系统（MQTT Broker）
> - **下行**：本系统 → 设备/节点

### 2.1 上行 Topic（设备 → 服务端）

| Topic | 说明 | 旧项目处理入口 | 新项目处理入口 | 新项目状态 |
|---|---|---|---|---|
| `sensorValue` | 货位重量/数量变更上报 | `Services/MqttServer/MqttServerService.cs:54-57` → `MyMqttService.UpdateDataOfCabinetWeightChange` | `LowValueCabinet.Infrastructure/Services/MqttInboundService.cs:44-47` → `HandleSensorValueAsync` | ✅已实现 |
| `cabinetInfo` | 货柜信息上报（MAC/IP/名称等） | `Services/MqttServer/MqttServerService.cs:59-62` → `MyMqttService.SaveCabinetMacAndIP` | `LowValueCabinet.Infrastructure/Services/MqttInboundService.cs:50-53` → `HandleCabinetInfoAsync` | ✅已实现（已兼容旧字段） |
| `httpOtaInfo` | OTA 状态/信息上报 | `Services/MqttServer/MqttServerService.cs:63-66` → `MyMqttService.UpdateDataOfOtaInfo` | 无 | ❌未实现 |
| `meshMsg/from/#` | mesh 网络上行封装（含 msgType） | `Services/MqttServer/MqttServerService.cs:68-108` | `LowValueCabinet.Infrastructure/Services/MqttInboundService.cs:56-60` | ✅已实现（部分 msgType） |

### 2.2 下行 Topic（服务端 → 设备）

| Topic | 说明 | 旧项目发送点（示例） | 新项目发送点 | 新项目状态 |
|---|---|---|---|---|
| `weightInfoValue/{cabinetMac}` | 下发货位绑定信息/阈值/显示页等 | `Controllers/WeightController.cs:163-165`、`Utility/Mqtt/BackgroundSyncDataService.cs:66-68` | `LowValueCabinet.Infrastructure/Services/DeviceControlService.cs:200-213` | ✅已实现 |
| `meshMsg/to/{cabinetMac}` | mesh 网络下发命令/配置主通道 | `Controllers/DeploymentController.cs:98-101`、`Controllers/OTAController.cs:*` | `LowValueCabinet.Infrastructure/Services/DeviceControlService.cs:111-120` 等 | ✅已实现（子集） |
| `meshMsg/to/broadcast` | 广播命令（发现/心跳） | `Controllers/AdminController.cs:548-551`、`Services/ConnectSateService.cs:206-207` | `LowValueCabinet.Infrastructure/Services/DeviceControlService.cs:55` | ✅已实现 |
| `topCommand` | 顶层命令通道（旧设备发现常用） | `Controllers/DeploymentController.cs:62-65`、`Controllers/AdminController.cs:547-550` | `LowValueCabinet.Infrastructure/Services/DeviceControlService.cs:56` | ✅已实现（旧格式） |
| `mqttMsg/to/{sensorMac}` | 单节点下发（HTTP OTA/字体等） | `Controllers/OTAController.cs:802-836` | 无 | ❌未实现 |
| `CommandToSend/{cabinetMac}` | espNow/旧链路控制 | `Controllers/OTAController.cs:294-295` 等 | 无 | ❌未实现 |
| `revCommand/{cabinetMac}` | espNow/旧链路控制（另一方向） | `Services/BackLightService.cs:145`（旧项目注释/历史） | 无 | ❌未实现 |
| `OtaEnable/*` `otaByHttp/*` `uploadEnable/*` `uploadByHttp/*` | OTA/上传控制 topic 族 | `Controllers/OTAController.cs:266-492` | 无 | ❌未实现 |

---

## 3. 上行消息规范（Payload）

### 3.1 `sensorValue`（货位重量/数量变化）

- Topic：`sensorValue`
- 方向：上行
- Payload：JSON
- 核心字段（旧项目模型）：`lvcabinetWeb/Models/ItemModels.cs:23-30`

```json
{
  "msgType": "sensorValue",
  "sensorid": "DC:88:6A:85:EC:24",
  "totalweight": 123.45,
  "total": 10
}
```

处理入口：
- 旧项目：`lvcabinetWeb/Services/MqttServer/MqttServerService.cs:54-57`
- 新项目：`LowValueCabinet.Infrastructure/Services/MqttInboundService.cs:150-165`（解析并交给防抖/库存更新）

备注：
- 旧项目还会把传感器 id 写入 `MqttSendSensorID` 表用于页面展示：`lvcabinetWeb/Services/MyMqttService.cs:275-305`
- 新项目走“唯一库存更新用例”，写历史/驱动监控：`LowValueCabinet.Infrastructure/Services/InventoryUpdateUseCase.cs:36-120`

### 3.2 `cabinetInfo`（货柜信息）

- Topic：`cabinetInfo`
- 方向：上行
- Payload：JSON

旧项目常见字段：
```json
{
  "cabinetMac": "AA:BB:CC:DD:EE:FF",
  "cabinetIp": "192.168.5.123",
  "brocastMac": "xx:xx:xx:xx:xx:xx"
}
```

mesh 上行封装时也可能出现：
```json
{
  "msgType": "cabinetInfo",
  "cabinetMac": "AA:BB:CC:DD:EE:FF",
  "cabinetIp": "192.168.5.123",
  "cabinetName": "一号货架"
}
```

处理入口：
- 旧项目落表并更新货柜状态：`lvcabinetWeb/Services/MyMqttService.cs:124-168`
- 新项目落表：`LowValueCabinet.Infrastructure/Services/MqttInboundService.cs:168-194`（落表 `SendedMacAndIps`）
- 新项目兼容解析：`LowValueCabinet.Infrastructure/Services/MqttInboundService.cs:251-301`

### 3.3 `httpOtaInfo`（OTA 信息上报）

- Topic：`httpOtaInfo`
- 方向：上行
- Payload：字符串（旧项目原样保存）

处理入口：
- 旧项目：`lvcabinetWeb/Services/MqttServer/MqttServerService.cs:63-66` → `MyMqttService.UpdateDataOfOtaInfo`
- 新项目：❌未实现

### 3.4 `meshMsg/from/{cabinetMac}`（mesh 上行封装）

- Topic：`meshMsg/from/{cabinetMac}`（旧项目服务端订阅 `meshMsg/from/#`）
- 方向：上行
- Payload：JSON，必须包含 `msgType`

#### 3.4.1 `msgType = sensorValue`
- 语义同 `sensorValue`，只是包在 mesh 通道里。

旧项目分发：`lvcabinetWeb/Services/MqttServer/MqttServerService.cs:73-76`

新项目分发：`LowValueCabinet.Infrastructure/Services/MqttInboundService.cs:79-83`

#### 3.4.2 `msgType = cabinetInfo`
- 语义同 `cabinetInfo`。

#### 3.4.3 `msgType = returnWeightMac`（货位发现/回报）

旧项目用途：用于验证/发现货位，页面也会展示：
- 前端处理示例：`lvcabinetWeb/Views/Allocation/Weight.cshtml:829-837`
- 服务端分发：`lvcabinetWeb/Services/MqttServer/MqttServerService.cs:81-86`

常见字段（旧项目页面使用到）：
```json
{
  "msgType": "returnWeightMac",
  "cabinetMac": "AA:BB:CC:DD:EE:FF",
  "weightMac": "11:22:33:44:55:66",
  "weightName": "11",
  "subCode": "xxx-xxx",
  "oldOTAVersion": "1.0"
}
```

新项目实现（已补齐落库）：
- Upsert 落表 `NeighborSensors`（用于“发现货位列表”）：`LowValueCabinet.Infrastructure/Services/MqttInboundService.cs:97-148`

---

## 4. 下行消息规范（Payload）

### 4.1 `weightInfoValue/{cabinetMac}` + `meshMsg/to/{cabinetMac}`：`msgType=setWeightInfo`

> 旧项目下发货位绑定/阈值/显示页等信息，会同时发到两个 topic：
> - `weightInfoValue/{cabinetMac}`
> - `meshMsg/to/{cabinetMac}`
>
> 代表代码：`lvcabinetWeb/Services/SendMqttService.cs:50-52`

字段模型（旧项目 `SendToMQttWeightInfoClass`）：`lvcabinetWeb/Models/ItemModels.cs:134-153`

#### 4.1.1 绑定商品/下发货位信息（示例）
```json
{
  "msgType": "setWeightInfo",
  "cabinetMac": "AA:BB:CC:DD:EE:FF",
  "sensorid": "11:22:33:44:55:66",
  "weightName": "11",
  "subCode": "123-456",
  "name": "棉签",
  "type": "10cm",
  "offset": 0,
  "scale": 1,
  "unitWeight": 1.2,
  "warnlimit": 5,
  "sensorThreshold": 0,
  "broadcastAddress": "xx:xx:xx:xx:xx:xx",
  "page": 1
}
```

旧项目发送点（示例）：
- 绑定后下发：`lvcabinetWeb/Utility/Mqtt/BackgroundSyncDataService.cs:50-68`
- 更新阈值：`lvcabinetWeb/Controllers/WeightController.cs:149-165`

新项目发送点（兼容旧协议）：
- `LowValueCabinet.Infrastructure/Services/DeviceControlService.cs:171-245`

#### 4.1.2 切换屏幕页（示例）
旧项目会下发 page：`lvcabinetWeb/Controllers/DeploymentController.cs:346-364`

### 4.2 背光控制（旧项目协议）

- Topic：`meshMsg/to/{cabinetMac}`
- Payload：`msgType=setWeightInfo` + `backLightMode=true/false`（并带 `sensorid=broadcast`）

旧项目发送点：
- `lvcabinetWeb/Services/BackLightService.cs:62-71`

示例：
```json
{
  "msgType": "setWeightInfo",
  "cabinetMac": "AA:BB:CC:DD:EE:FF",
  "sensorid": "broadcast",
  "backLightMode": false
}
```

新项目兼容实现：
- `LowValueCabinet.Infrastructure/Services/DeviceControlService.cs:301-328`

### 4.3 设备发现/心跳（旧项目）

#### 4.3.1 广播发现货柜
- Topic：`meshMsg/to/broadcast`
- Payload：
```json
{ "msgType": "getCabinetInfo", "cabinetMac": "broadcast" }
```

旧项目发送点：
- `lvcabinetWeb/Controllers/DeploymentController.cs:61-66`
- `lvcabinetWeb/Controllers/AdminController.cs:542-551`

新项目发送点：
- `LowValueCabinet.Infrastructure/Services/DeviceControlService.cs:43-64`

#### 4.3.2 `topCommand`（旧设备兼容）
- Topic：`topCommand`
- Payload（旧项目常用）：
```
{'command':'getCabinetInfo'}
```

新项目兼容实现：
- `LowValueCabinet.Infrastructure/Services/DeviceControlService.cs:54-56`

### 4.4 获取货位列表（旧项目）

- Topic：`meshMsg/to/{cabinetMac}`
- Payload：
```json
{ "msgType": "GetWeightList", "cabinetMac": "AA:BB:CC:DD:EE:FF", "sensorid": "broadcast" }
```

旧项目发送点：
- `lvcabinetWeb/Controllers/DeploymentController.cs:83-101`

新项目发送点：
- `LowValueCabinet.Infrastructure/Services/DeviceControlService.cs:100-120`

设备回包：见上行 `returnWeightMac`。

---

## 5. OTA / 升级 / 文件相关（旧项目全量 topic，当前新项目未实现）

> 以下 topic 在旧项目存在明确代码实现，但在新项目（LowValueCabinet）目前为 **未实现**。

### 5.1 `httpOtaInfo` 上行（设备 → 服务端）
- Topic：`httpOtaInfo`
- 旧项目落库：`lvcabinetWeb/Services/MyMqttService.cs:358-384`

### 5.2 espNow / HTTP OTA topic
- `OtaEnable/{cabinetMac}`、`otaByHttp/{cabinetMac}`
- `OtaEnable/espNowReciever`、`otaByHttp/espNowReciever`
- `OtaEnable/espNowSender`、`otaByHttp/espNowSender`
- `uploadEnable/espNowSender`、`uploadByHttp/espNowSender`

旧项目发送点：`lvcabinetWeb/Controllers/OTAController.cs:261-492`

### 5.3 `mqttMsg/to/{sensorMac}`（单节点 OTA/字体）
旧项目发送点：`lvcabinetWeb/Controllers/OTAController.cs:794-836`

### 5.4 mesh OTA msgType（通过 `meshMsg/to/{cabinetMac}`）
旧项目实现 msgType（示例，不限于）：
- `mqttGateNodeOTA`
- `sUartGateNodeOTA`
- `meshNodeOTA`
- `meshNodeUploadFile`
- `meshNodeSetFileVersion`

旧项目发送点：`lvcabinetWeb/Controllers/OTAController.cs:501-790`

### 5.5 二进制文件直推（MQTT retain）
- 旧项目支持将文件流发布到任意 topic（由 UI 传入）：`lvcabinetWeb/Controllers/OTAController.cs:165-209`
- Broker 发布时 `RetainFlag(true)`：`lvcabinetWeb/Services/MqttServer/MqttServerService.cs:154-162`

---

## 6. 新项目实现状态索引（方便定位）

- MQTT Broker 启动/鉴权：
  - `LowValueCabinet.Infrastructure/Services/MqttService.cs:39-97`
  - `LowValueCabinet.Infrastructure/Workers/MqttHostedService.cs:31-66`
- 上行处理（topic → payload → 分发）：
  - `LowValueCabinet.Infrastructure/Services/MqttInboundService.cs:35-61`
  - mesh 分发：`LowValueCabinet.Infrastructure/Services/MqttInboundService.cs:68-95`
  - returnWeightMac 落库：`LowValueCabinet.Infrastructure/Services/MqttInboundService.cs:97-148`
- 下行封装（设备控制）：
  - `LowValueCabinet.Infrastructure/Services/DeviceControlService.cs:43-432`

---

## 7. 备注（协议一致性提醒）

- 旧项目中存在多处“同一命令连发两次/三次”以提高到达率（含 `Task.Delay`）。
- 若设备固件严格按旧协议解析：
  - 背光必须是 `msgType=setWeightInfo + backLightMode`（不是 `setBackLight`）
  - `topCommand` 可能只认 `{'command':'getCabinetInfo'}` 这种旧格式

---

## 工具调用简报

- 工具：`grep_search`
  - 触发原因：提取旧/新项目中出现的 topic、msgType、Publish/Subscribe 位置，避免遗漏
  - 输入摘要：按 topic 关键词与 `msgType` 正则扫描
  - 结果概览：已确认旧项目全量 topic 清单；新项目目前仅实现子集并已标注
  - 时间戳：2026-01-06

- 工具：`read_file`
  - 触发原因：读取关键实现文件以确认字段与处理入口（行号引用）
  - 结果概览：确认新项目 `MqttInboundService/DeviceControlService` 与旧项目对应控制器/服务
  - 时间戳：2026-01-06
