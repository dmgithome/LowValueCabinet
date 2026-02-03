using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Web.Controllers;

/// <summary>
/// SPD 同步管理控制器
/// </summary>
public class SpdController : Controller
{
    private readonly ISpdService _spdService;
    private readonly AppDbContext _context;

    public SpdController(ISpdService spdService, AppDbContext context)
    {
        _spdService = spdService;
        _context = context;
    }

    /// <summary>
    /// 同步状态首页
    /// </summary>
    public async Task<IActionResult> Index()
    {
        var goodsCursor = await _spdService.GetCursorAsync("goods");
        var repoCursor = await _spdService.GetCursorAsync("repository");

        var goodsCount = await _context.Goods.CountAsync();
        var repoCount = await _context.RepositoryTrees.CountAsync();

        ViewBag.GoodsCursor = goodsCursor;
        ViewBag.RepoCursor = repoCursor;
        ViewBag.GoodsCount = goodsCount;
        ViewBag.RepoCount = repoCount;

        return View();
    }

    /// <summary>
    /// 仓库列表
    /// </summary>
    public async Task<IActionResult> Repositories()
    {
        var repositories = await _context.RepositoryTrees
            .OrderBy(r => r.ParentRpId)
            .ThenBy(r => r.Name)
            .ToListAsync();

        var cursor = await _spdService.GetCursorAsync("repository");
        ViewBag.Cursor = cursor;

        return View(repositories);
    }

    /// <summary>
    /// 手动同步仓库
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SyncRepositories()
    {
        var result = await _spdService.SyncRepositoriesAsync();

        if (result.IsSuccess)
        {
            TempData["Success"] = $"仓库同步成功: {result.Data?.Message}";
        }
        else
        {
            TempData["Error"] = $"仓库同步失败: {result.ErrorMessage}";
        }

        return RedirectToAction(nameof(Repositories));
    }

    /// <summary>
    /// 商品列表
    /// </summary>
    public async Task<IActionResult> Goods(string? subCode, string? name, int pageIndex = 1, int pageSize = 20)
    {
        var query = _context.Goods.AsQueryable();

        if (!string.IsNullOrEmpty(subCode))
            query = query.Where(g => g.SubCode.Contains(subCode));

        if (!string.IsNullOrEmpty(name))
            query = query.Where(g => g.Name.Contains(name));

        var totalCount = await query.CountAsync();

        var goods = await query
            .OrderBy(g => g.SubCode)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var cursor = await _spdService.GetCursorAsync("goods");

        ViewBag.Cursor = cursor;
        ViewBag.SubCode = subCode;
        ViewBag.Name = name;
        ViewBag.PageIndex = pageIndex;
        ViewBag.PageSize = pageSize;
        ViewBag.TotalCount = totalCount;
        ViewBag.TotalPages = (int)Math.Ceiling((double)totalCount / pageSize);

        return View(goods);
    }

    /// <summary>
    /// 手动全量同步商品
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SyncAllGoods()
    {
        var result = await _spdService.SyncAllGoodsAsync();

        if (result.IsSuccess)
        {
            TempData["Success"] = $"商品全量同步成功: {result.Data?.Message}";
        }
        else
        {
            TempData["Error"] = $"商品全量同步失败: {result.ErrorMessage}";
        }

        return RedirectToAction(nameof(Goods));
    }

    /// <summary>
    /// 手动增量同步商品
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SyncGoodsIncremental()
    {
        var result = await _spdService.SyncGoodsIncrementalAsync();

        if (result.IsSuccess)
        {
            TempData["Success"] = $"商品增量同步成功: {result.Data?.Message}";
        }
        else
        {
            TempData["Error"] = $"商品增量同步失败: {result.ErrorMessage}";
        }

        return RedirectToAction(nameof(Goods));
    }
}
