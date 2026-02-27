using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Text.Json;
using LowValueCabinet.Application.Common;
using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Common;
using LowValueCabinet.Domain.Entities.Apply;
using LowValueCabinet.Domain.Entities.Integration;
using LowValueCabinet.Domain.Entities.Inventory;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LowValueCabinet.Infrastructure.Services;

/// <summary>
/// SPD 集成服务实现
/// </summary>
public class SpdService : ISpdService
{
    private readonly AppDbContext _context;
    private readonly ILogger<SpdService> _logger;
    private readonly SpdOptions _options;
    private readonly HttpClient _httpClient;

    public SpdService(
        AppDbContext context,
        ILogger<SpdService> logger,
        IOptions<SpdOptions> options,
        IHttpClientFactory httpClientFactory)
    {
        _context = context;
        _logger = logger;
        _options = options.Value;
        _httpClient = httpClientFactory.CreateClient("Spd");
    }

    /// <summary>
    /// 从数据库获取端点 URL
    /// </summary>
    private async Task<string?> GetEndpointUrlAsync(string name)
    {
        var endpoint = await _context.IntegrationEndpoints
            .FirstOrDefaultAsync(e => e.Name == name && e.IsEnabled);
        return endpoint?.Url;
    }

    /// <summary>
    /// 获取仓库列表 URL
    /// </summary>
    private async Task<string?> GetRepositoryUrlAsync()
    {
        // 优先从数据库获取，其次从配置获取
        var url = await GetEndpointUrlAsync("仓库列表");
        return !string.IsNullOrEmpty(url) ? url : _options.RepositoryUrl;
    }

    /// <summary>
    /// 获取商品字典 URL
    /// </summary>
    private async Task<string?> GetGoodsUrlAsync()
    {
        var url = await GetEndpointUrlAsync("商品字典");
        return !string.IsNullOrEmpty(url) ? url : _options.GoodsUrl;
    }

    /// <summary>
    /// 获取科室申领 URL
    /// </summary>
    private async Task<string?> GetSubmitOrderUrlAsync()
    {
        var url = await GetEndpointUrlAsync("科室申领");
        return !string.IsNullOrEmpty(url) ? url : _options.SubmitOrderUrl;
    }

    private async Task<string?> GetBindRepositoryUrlAsync()
    {
        var url = await GetEndpointUrlAsync("绑定仓库");
        return !string.IsNullOrEmpty(url) ? url : _options.BindRepositoryUrl;
    }

    private async Task<string?> GetUnbindRepositoryUrlAsync()
    {
        var url = await GetEndpointUrlAsync("解绑仓库");
        return !string.IsNullOrEmpty(url) ? url : _options.UnbindRepositoryUrl;
    }

    private static bool IsSpdSuccess(JsonObject? obj, out string? message)
    {
        message = null;
        if (obj == null)
            return false;

        static int? GetInt(JsonObject o, string key)
        {
            if (o[key] is not JsonValue v)
                return null;

            if (v.TryGetValue<int>(out var i))
                return i;

            if (v.TryGetValue<long>(out var l))
                return (int)l;

            if (v.TryGetValue<string>(out var s) && int.TryParse(s, out var parsed))
                return parsed;

            return null;
        }

        static bool? GetBool(JsonObject o, string key)
        {
            if (o[key] is not JsonValue v)
                return null;

            if (v.TryGetValue<bool>(out var b))
                return b;

            if (v.TryGetValue<string>(out var s) && bool.TryParse(s, out var parsed))
                return parsed;

            return null;
        }

        static string? GetString(JsonObject o, string key)
        {
            if (o[key] is not JsonValue v)
                return null;

            if (v.TryGetValue<string>(out var s))
                return s;

            return v.ToString();
        }

        // message candidates
        message = GetString(obj, "message")
                  ?? GetString(obj, "msg")
                  ?? GetString(obj, "resultMsg");

        // success variants (cover both hcw + old lvcabinetWeb style)
        var code = GetInt(obj, "code");
        var status = GetInt(obj, "status");
        var success = GetBool(obj, "success");
        var resultSuccess = GetBool(obj, "resultSuccess");

        if (code == 200 || status == 200 || success == true || resultSuccess == true)
            return true;

        return false;
    }

    private static async Task<JsonObject?> ReadJsonObjectSafeAsync(HttpResponseMessage response)
    {
        try
        {
            var content = await response.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(content))
                return null;

            var node = JsonNode.Parse(content);
            return node as JsonObject;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    // ========================================
    // 仓库同步
    // ========================================

    public async Task<Result<List<RepositoryTree>>> GetRepositoriesFromSpdAsync()
    {
        var repositoryUrl = await GetRepositoryUrlAsync();
        if (string.IsNullOrEmpty(repositoryUrl))
            return Result.Failure<List<RepositoryTree>>("仓库同步 URL 未配置");

        try
        {
            _logger.LogInformation("开始从 SPD 获取仓库列表: {Url}", repositoryUrl);
            var response = await _httpClient.GetAsync(repositoryUrl);
            response.EnsureSuccessStatusCode();

            var content = await response.Content.ReadAsStringAsync();
            _logger.LogDebug("SPD 仓库响应: {Content}", content);

            var spdResponse = JsonSerializer.Deserialize<SpdRepositoryResponse>(content, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            // 兼容两种格式：Data 或 ResultOBJ
            var spdData = spdResponse?.Data ?? spdResponse?.ResultOBJ;
            if (spdData == null || !spdData.Any())
                return Result.Failure<List<RepositoryTree>>("SPD 返回数据为空");

            var repositories = spdData.Select(r => new RepositoryTree
            {
                RpId = r.Id,
                Code = r.Code,
                Name = r.Name,
                Type = r.Type,
                ParentRpId = r.ParentId ?? 0
            }).ToList();

            _logger.LogInformation("从 SPD 获取仓库成功，数量: {Count}", repositories.Count);
            return Result.Success(repositories);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "从 SPD 获取仓库失败");
            return Result.Failure<List<RepositoryTree>>($"从 SPD 获取仓库失败: {ex.Message}");
        }
    }

    public async Task<Result<SyncResult>> SyncRepositoriesAsync()
    {
        var getResult = await GetRepositoriesFromSpdAsync();
        if (!getResult.IsSuccess)
            return Result.Failure<SyncResult>(getResult.ErrorMessage!);

        var spdRepositories = getResult.Data!;
        var localRepositories = await _context.RepositoryTrees.ToListAsync();

        var syncResult = new SyncResult { TotalCount = spdRepositories.Count };

        // 新增或更新
        foreach (var spdRepo in spdRepositories)
        {
            var local = localRepositories.FirstOrDefault(r => r.RpId == spdRepo.RpId);
            if (local == null)
            {
                spdRepo.CreatedAt = DateTime.Now;
                spdRepo.UpdatedAt = DateTime.Now;
                _context.RepositoryTrees.Add(spdRepo);
                syncResult.AddedCount++;
            }
            else
            {
                local.Code = spdRepo.Code;
                local.Name = spdRepo.Name;
                local.Type = spdRepo.Type;
                local.ParentRpId = spdRepo.ParentRpId;
                local.UpdatedAt = DateTime.Now;
                syncResult.UpdatedCount++;
            }
        }

        // 删除不存在的
        var spdRpIds = spdRepositories.Select(r => r.RpId).ToHashSet();
        var toDelete = localRepositories.Where(r => !spdRpIds.Contains(r.RpId)).ToList();
        foreach (var repo in toDelete)
        {
            _context.RepositoryTrees.Remove(repo);
            syncResult.DeletedCount++;
        }

        await _context.SaveChangesAsync();

        // 更新游标
        await UpdateCursorAsync("repository", DateTime.Now, "成功", syncResult.TotalCount);

        syncResult.Message = $"同步完成: 新增 {syncResult.AddedCount}, 更新 {syncResult.UpdatedCount}, 删除 {syncResult.DeletedCount}";
        _logger.LogInformation("仓库同步完成: {Message}", syncResult.Message);

        return Result.Success(syncResult);
    }

    // ========================================
    // 商品同步
    // ========================================

    public async Task<Result<List<Goods>>> GetAllGoodsFromSpdAsync()
    {
        var goodsUrl = await GetGoodsUrlAsync();
        if (string.IsNullOrEmpty(goodsUrl))
            return Result.Failure<List<Goods>>("商品同步 URL 未配置");

        try
        {
            _logger.LogInformation("开始从 SPD 获取全量商品: {Url}", goodsUrl);
            var response = await _httpClient.GetAsync(goodsUrl);
            response.EnsureSuccessStatusCode();

            var content = await response.Content.ReadAsStringAsync();
            _logger.LogDebug("SPD 商品响应长度: {Length}", content.Length);

            var spdResponse = JsonSerializer.Deserialize<SpdGoodsResponse>(content, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            // 兼容两种格式：Data 或 ResultOBJ
            var spdData = spdResponse?.Data ?? spdResponse?.ResultOBJ;
            if (spdData == null || !spdData.Any())
                return Result.Failure<List<Goods>>("SPD 返回数据为空");

            var goods = MapSpdGoodsToLocal(spdData);

            _logger.LogInformation("从 SPD 获取全量商品成功，数量: {Count}", goods.Count);
            return Result.Success(goods);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "从 SPD 获取全量商品失败");
            return Result.Failure<List<Goods>>($"从 SPD 获取全量商品失败: {ex.Message}");
        }
    }

    public async Task<Result<List<Goods>>> GetGoodsIncrementalFromSpdAsync(DateTime startDate)
    {
        var goodsUrl = await GetGoodsUrlAsync();
        if (string.IsNullOrEmpty(goodsUrl))
            return Result.Failure<List<Goods>>("商品同步 URL 未配置");

        try
        {
            var url = $"{goodsUrl}?startDate={startDate:yyyy-MM-dd HH:mm:ss}";
            _logger.LogInformation("开始从 SPD 获取增量商品: {Url}", url);
            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var content = await response.Content.ReadAsStringAsync();
            var spdResponse = JsonSerializer.Deserialize<SpdGoodsResponse>(content, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            // 兼容两种格式：Data 或 ResultOBJ
            var spdData = spdResponse?.Data ?? spdResponse?.ResultOBJ;
            if (spdData == null || !spdData.Any())
                return Result.Success(new List<Goods>());

            var goods = MapSpdGoodsToLocal(spdData);

            _logger.LogInformation("从 SPD 获取增量商品成功，数量: {Count}", goods.Count);
            return Result.Success(goods);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "从 SPD 获取增量商品失败");
            return Result.Failure<List<Goods>>($"从 SPD 获取增量商品失败: {ex.Message}");
        }
    }

    public async Task<Result<SyncResult>> SyncAllGoodsAsync()
    {
        var getResult = await GetAllGoodsFromSpdAsync();
        if (!getResult.IsSuccess)
            return Result.Failure<SyncResult>(getResult.ErrorMessage!);

        var syncResult = await SyncGoodsToLocalAsync(getResult.Data!, isFullSync: true);

        // 更新游标
        await UpdateCursorAsync("goods", DateTime.Now, "全量同步成功", syncResult.TotalCount);

        return Result.Success(syncResult);
    }

    public async Task<Result<SyncResult>> SyncGoodsIncrementalAsync()
    {
        var cursor = await GetCursorAsync("goods");
        if (cursor == null)
        {
            // 游标不存在，执行全量同步
            _logger.LogInformation("商品游标不存在，执行全量同步");
            return await SyncAllGoodsAsync();
        }

        var getResult = await GetGoodsIncrementalFromSpdAsync(cursor.CursorValue);
        if (!getResult.IsSuccess)
            return Result.Failure<SyncResult>(getResult.ErrorMessage!);

        if (!getResult.Data!.Any())
        {
            _logger.LogDebug("增量同步无新数据");
            return Result.Success(new SyncResult { Message = "无新数据" });
        }

        var syncResult = await SyncGoodsToLocalAsync(getResult.Data!, isFullSync: false);

        // 更新游标
        await UpdateCursorAsync("goods", DateTime.Now, "增量同步成功", syncResult.TotalCount);

        return Result.Success(syncResult);
    }

    private async Task<SyncResult> SyncGoodsToLocalAsync(List<Goods> spdGoods, bool isFullSync)
    {
        var syncResult = new SyncResult { TotalCount = spdGoods.Count };

        var subCodes = spdGoods.Select(g => g.SubCode).Distinct().ToList();
        var localGoodsList = await _context.Goods
            .Where(g => subCodes.Contains(g.SubCode))
            .ToListAsync();
        var localGoodsMap = localGoodsList.ToDictionary(g => g.SubCode);

        foreach (var spdItem in spdGoods)
        {
            localGoodsMap.TryGetValue(spdItem.SubCode, out var local);
            if (local == null)
            {
                spdItem.CreatedAt = DateTime.Now;
                spdItem.UpdatedAt = DateTime.Now;
                _context.Goods.Add(spdItem);
                syncResult.AddedCount++;
            }
            else
            {
                // 更新字段
                local.Name = spdItem.Name;
                local.Spec = spdItem.Spec;
                local.Brand = spdItem.Brand;
                local.Unit = spdItem.Unit;
                local.Supplier = spdItem.Supplier;
                local.Manufacturer = spdItem.Manufacturer;
                local.SpmId = spdItem.SpmId;
                local.SpsId = spdItem.SpsId;
                local.MainCode = spdItem.MainCode;
                local.ProcPkgSpec = spdItem.ProcPkgSpec;
                local.ProcPkgUnitNum = spdItem.ProcPkgUnitNum;
                local.ProcPkgUnit = spdItem.ProcPkgUnit;
                local.SellPkgSpec = spdItem.SellPkgSpec;
                local.SellPkgUnitNum = (int?)spdItem.SellPkgUnitNum;
                local.SellPkgUnit = spdItem.SellPkgUnit;
                local.HospId = spdItem.HospId;
                local.UnitWeight = spdItem.UnitWeight;
                local.IsEnabled = spdItem.IsEnabled;
                local.UpdatedAt = DateTime.Now;
                syncResult.UpdatedCount++;
            }
        }

        if (isFullSync)
        {
            var toDisable = await _context.Goods
                .Where(g => !subCodes.Contains(g.SubCode) && g.IsEnabled)
                .ToListAsync();

            foreach (var item in toDisable)
            {
                item.IsEnabled = false;
                item.UpdatedAt = DateTime.Now;
            }
        }

        await _context.SaveChangesAsync();

        syncResult.Message = $"同步完成: 新增 {syncResult.AddedCount}, 更新 {syncResult.UpdatedCount}";
        _logger.LogInformation("商品同步完成: {Message}", syncResult.Message);

        return syncResult;
    }

    private List<Goods> MapSpdGoodsToLocal(List<SpdGoodsItem> spdItems)
    {
        return spdItems.Select(s => new Goods
        {
            SubCode = s.SubCode ?? string.Empty,
            Name = s.Name ?? string.Empty,
            Spec = s.Spec,
            Brand = s.Brand,
            Unit = s.Unit,
            Supplier = s.Supplier,
            Manufacturer = s.Manufacturer,
            SpmId = s.SpmId,
            SpsId = s.SpsId,
            MainCode = s.MainCode,
            ProcPkgSpec = s.ProcPkgSpec,
            ProcPkgUnitNum = s.ProcPkgUnitNum,
            ProcPkgUnit = s.ProcPkgUnit,
            SellPkgSpec = s.SellPkgSpec,
            SellPkgUnitNum = (int?)s.SellPkgUnitNum,
            SellPkgUnit = s.SellPkgUnit,
            HospId = s.HospId,
            UnitWeight = s.UnitWeight,
            IsEnabled = s.IsEnabled ?? true
        }).ToList();
    }

    // ========================================
    // 申领单提交
    // ========================================

    public async Task<Result<string>> SubmitApplyOrderAsync(ApplyOrder order, IEnumerable<ApplyItem> items)
    {
        var submitOrderUrl = await GetSubmitOrderUrlAsync();
        if (string.IsNullOrEmpty(submitOrderUrl))
            return Result.Failure<string>("申领单提交 URL 未配置");

        try
        {
            if (order.RepositoryId <= 0)
            {
                return Result.Failure<string>("申领单未绑定仓库，无法提交");
            }

            var itemList = items.ToList();
            if (!itemList.Any())
            {
                return Result.Failure<string>("申领单明细为空，无法提交");
            }

            var subCodes = itemList
                .Select(i => i.SubCode)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct()
                .ToList();

            var goodsMap = await _context.Goods
                .Where(g => subCodes.Contains(g.SubCode))
                .ToDictionaryAsync(g => g.SubCode);

            var invalidItems = itemList
                .Where(i => !goodsMap.ContainsKey(i.SubCode) || goodsMap[i.SubCode].SpsId <= 0)
                .ToList();

            if (invalidItems.Any())
            {
                var invalidSubCodes = string.Join(", ", invalidItems.Select(i => i.SubCode));
                return Result.Failure<string>($"申领商品缺少 SpsId 或不存在: {invalidSubCodes}");
            }

            var request = new SpdApplyOrderRequest
            {
                OrderNo = order.Code,
                CabinetGroupId = order.CabinetGroupId,
                ApplyTime = order.CreatedAt,
                Items = itemList.Select(i => new SpdApplyItemRequest
                {
                    SubCode = i.SubCode,
                    GoodsName = i.GoodsName,
                    Spec = goodsMap[i.SubCode].Spec,
                    NeedNumber = i.Quantity,
                    SpsId = goodsMap[i.SubCode].SpsId
                }).ToList()
            };

            _logger.LogInformation("提交申领单到 SPD: {Url}, OrderNo={OrderNo}", submitOrderUrl, order.Code);
            var response = await _httpClient.PostAsJsonAsync(submitOrderUrl, request);
            response.EnsureSuccessStatusCode();

            var content = await response.Content.ReadAsStringAsync();
            var spdResponse = JsonSerializer.Deserialize<SpdSubmitOrderResponse>(content, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (spdResponse == null || !spdResponse.Success)
            {
                var errorMsg = spdResponse?.Message ?? "SPD 返回失败";
                _logger.LogWarning("申领单提交失败: {Error}", errorMsg);
                return Result.Failure<string>(errorMsg);
            }

            _logger.LogInformation("申领单提交成功: OrderNo={OrderNo}, SpdOrderNo={SpdOrderNo}",
                order.Code, spdResponse.SpdOrderNo);

            return Result.Success(spdResponse.SpdOrderNo ?? order.Code);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "申领单提交异常: OrderNo={OrderNo}", order.Code);
            return Result.Failure<string>($"申领单提交异常: {ex.Message}");
        }
    }

    // ========================================
    // 仓库绑定（SPD）
    // ========================================

    public async Task<Result> BindRepositoryAsync(int rpId, string sdCode, string sdIp, int sdType, string rpName)
    {
        var bindUrl = await GetBindRepositoryUrlAsync();
        if (string.IsNullOrWhiteSpace(bindUrl))
            return Result.Failure("绑定仓库 URL 未配置");

        if (rpId <= 0 || string.IsNullOrWhiteSpace(sdCode) || string.IsNullOrWhiteSpace(sdIp) || sdType <= 0 || string.IsNullOrWhiteSpace(rpName))
            return Result.Failure("参数不能为空");

        try
        {
            var body = new
            {
                rpId = rpId,
                sdCode = sdCode,
                sdIp = sdIp,
                sdType = sdType
            };

            _logger.LogInformation("开始绑定 SPD 仓库: Url={Url}, RpId={RpId}, SdCode={SdCode}, SdIp={SdIp}, SdType={SdType}",
                bindUrl, rpId, sdCode, sdIp, sdType);

            var response = await _httpClient.PostAsJsonAsync(bindUrl, body);
            var obj = await ReadJsonObjectSafeAsync(response);

            if (obj != null && IsSpdSuccess(obj, out var msg))
            {
                _logger.LogInformation("绑定 SPD 仓库成功: RpId={RpId}", rpId);
                return Result.Success();
            }

            var errorMessage = obj?["message"]?.ToString()
                              ?? obj?["msg"]?.ToString()
                              ?? obj?["resultMsg"]?.ToString()
                              ?? (response.IsSuccessStatusCode ? "SPD 返回失败" : $"HTTP {(int)response.StatusCode}");

            _logger.LogWarning("绑定 SPD 仓库失败: RpId={RpId}, Error={Error}", rpId, errorMessage);
            return Result.Failure(errorMessage);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "绑定 SPD 仓库异常: RpId={RpId}", rpId);
            return Result.Failure($"异常: {ex.Message}");
        }
    }

    public async Task<Result> UnbindRepositoryAsync(string sdCode)
    {
        var unbindUrl = await GetUnbindRepositoryUrlAsync();
        if (string.IsNullOrWhiteSpace(unbindUrl))
            return Result.Failure("解绑仓库 URL 未配置");

        if (string.IsNullOrWhiteSpace(sdCode))
            return Result.Failure("参数不能为空");

        try
        {
            var url = $"{unbindUrl}?sdCode={Uri.EscapeDataString(sdCode)}";
            _logger.LogInformation("开始解绑 SPD 仓库: Url={Url}, SdCode={SdCode}", url, sdCode);

            var response = await _httpClient.GetAsync(url);
            var obj = await ReadJsonObjectSafeAsync(response);

            if (obj != null && IsSpdSuccess(obj, out var msg))
            {
                _logger.LogInformation("解绑 SPD 仓库成功: SdCode={SdCode}", sdCode);
                return Result.Success();
            }

            var errorMessage = obj?["message"]?.ToString()
                              ?? obj?["msg"]?.ToString()
                              ?? obj?["resultMsg"]?.ToString()
                              ?? (response.IsSuccessStatusCode ? "SPD 返回失败" : $"HTTP {(int)response.StatusCode}");

            _logger.LogWarning("解绑 SPD 仓库失败: SdCode={SdCode}, Error={Error}", sdCode, errorMessage);
            return Result.Failure(errorMessage);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "解绑 SPD 仓库异常: SdCode={SdCode}", sdCode);
            return Result.Failure($"异常: {ex.Message}");
        }
    }

    public async Task<Result> ForceUnbindRepositoryAsync(int rpId)
    {
        if (rpId <= 0)
            return Result.Failure("参数不能为空");

        return await UnbindRepositoryAsync(rpId.ToString());
    }

    // ========================================
    // 游标管理
    // ========================================

    public async Task<UpdateCursor?> GetCursorAsync(string name)
    {
        return await _context.UpdateCursors.FirstOrDefaultAsync(c => c.Name == name);
    }

    public async Task<Result> UpdateCursorAsync(string name, DateTime cursorValue, string? result = null, int count = 0)
    {
        var cursor = await _context.UpdateCursors.FirstOrDefaultAsync(c => c.Name == name);
        if (cursor == null)
        {
            cursor = new UpdateCursor
            {
                Name = name,
                CursorValue = cursorValue,
                LastSyncAt = DateTime.Now,
                LastSyncResult = result,
                LastSyncCount = count,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };
            _context.UpdateCursors.Add(cursor);
        }
        else
        {
            cursor.CursorValue = cursorValue;
            cursor.LastSyncAt = DateTime.Now;
            cursor.LastSyncResult = result;
            cursor.LastSyncCount = count;
            cursor.UpdatedAt = DateTime.Now;
        }

        await _context.SaveChangesAsync();
        return Result.Success();
    }
}

// ========================================
// SPD 响应模型
// ========================================

/// <summary>
/// SPD 通用响应包装器
/// </summary>
internal class SpdResponse<T>
{
    public bool ResultSuccess { get; set; }
    public int ResultCode { get; set; }
    public string? ResultMsg { get; set; }
    public T? ResultOBJ { get; set; }
}

internal class SpdRepositoryResponse
{
    public List<SpdRepositoryItem>? Data { get; set; }
    // 兼容 SPD 实际返回格式
    public List<SpdRepositoryItem>? ResultOBJ { get; set; }
    public bool ResultSuccess { get; set; }
}

internal class SpdRepositoryItem
{
    // SPD 实际返回的字段名是 id，映射到 RpId
    public int Id { get; set; }
    public int RpId { get => Id; set => Id = value; }
    public string? Code { get; set; }
    public string? Name { get; set; }
    public int? Type { get; set; }
    // SPD 返回的是 parentId
    public int? ParentId { get; set; }
    public int ParentRpId { get => ParentId ?? 0; set => ParentId = value; }
}

internal class SpdGoodsResponse
{
    public List<SpdGoodsItem>? Data { get; set; }
    // 兼容 SPD 实际返回格式
    public List<SpdGoodsItem>? ResultOBJ { get; set; }
    public bool ResultSuccess { get; set; }
}

internal class SpdGoodsItem
{
    public string? SubCode { get; set; }
    public string? Name { get; set; }
    // SPD 返回的字段名是 specifiacation（拼写错误）
    public string? Specifiacation { get; set; }
    public string? Spec { get => Specifiacation; set => Specifiacation = value; }
    public string? Brand { get; set; }
    public string? Unit { get; set; }
    public string? Supplier { get; set; }
    public string? Manufacturer { get; set; }
    public long? SpmId { get; set; }
    public long SpsId { get; set; }
    public string? MainCode { get; set; }
    public string? ProcPkgSpec { get; set; }
    public double? ProcPkgUnitNum { get; set; }
    public string? ProcPkgUnit { get; set; }
    public string? SellPkgSpec { get; set; }
    public double? SellPkgUnitNum { get; set; }
    public string? SellPkgUnit { get; set; }
    public int? HospId { get; set; }
    public decimal UnitWeight { get; set; }
    public bool? IsEnabled { get; set; }
}

internal class SpdApplyOrderRequest
{
    public string? OrderNo { get; set; }
    public int CabinetGroupId { get; set; }
    public DateTime ApplyTime { get; set; }
    public List<SpdApplyItemRequest>? Items { get; set; }
}

internal class SpdApplyItemRequest
{
    public string? SubCode { get; set; }
    public string? GoodsName { get; set; }
    public string? Spec { get; set; }
    public int NeedNumber { get; set; }
    public long SpsId { get; set; }
}

internal class SpdSubmitOrderResponse
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public string? SpdOrderNo { get; set; }
}
