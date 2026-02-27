using LowValueCabinet.Application.Interfaces;
using LowValueCabinet.Domain.Entities.Inventory;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace LowValueCabinet.Web.Controllers;

/// <summary>
/// 货架组管理控制器
/// </summary>
public class CabinetGroupsController : Controller
{
    private readonly ICabinetService _cabinetService;
    private readonly AppDbContext _context;

    public CabinetGroupsController(ICabinetService cabinetService, AppDbContext context)
    {
        _cabinetService = cabinetService;
        _context = context;
    }

    private async Task<(string Ip, bool Configured)> GetSpdBindLocalIpAsync()
    {
        var settings = await _context.MqttSettings.AsNoTracking().FirstOrDefaultAsync();
        var ip = settings?.LocalHostIp;
        if (string.IsNullOrWhiteSpace(ip))
            return ("127.0.0.1", false);

        return (ip.Trim(), true);
    }

    public async Task<IActionResult> Index(int pageIndex = 1, int pageSize = 20)
    {
        var result = await _cabinetService.GetCabinetGroupsAsync(pageIndex, pageSize);
        var (ip, configured) = await GetSpdBindLocalIpAsync();
        ViewBag.SpdBindLocalIp = ip;
        ViewBag.IsSpdBindLocalIpConfigured = configured;
        return View(result);
    }

    public async Task<IActionResult> Create()
    {
        var (ip, configured) = await GetSpdBindLocalIpAsync();
        var viewModel = new CabinetGroupEditViewModel
        {
            CabinetGroup = new CabinetGroup(),
            RepositoryList = await GetRepositoryListAsync(),
            SpdBindLocalIp = ip,
            IsSpdBindLocalIpConfigured = configured
        };
        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CabinetGroupEditViewModel viewModel)
    {
        if (!ModelState.IsValid)
        {
            viewModel.RepositoryList = await GetRepositoryListAsync();
            var (ip, configured) = await GetSpdBindLocalIpAsync();
            viewModel.SpdBindLocalIp = ip;
            viewModel.IsSpdBindLocalIpConfigured = configured;
            return View(viewModel);
        }

        // 如果选择了仓库，自动填充仓库名称
        if (viewModel.CabinetGroup.RpId > 0)
        {
            var repo = await _context.RepositoryTrees.FirstOrDefaultAsync(r => r.RpId == viewModel.CabinetGroup.RpId);
            if (repo != null)
                viewModel.CabinetGroup.BindRepName = repo.Name;
        }

        var result = await _cabinetService.CreateCabinetGroupAsync(viewModel.CabinetGroup);
        if (result.IsSuccess)
        {
            TempData["Success"] = "货架组创建成功";
            return RedirectToAction(nameof(Index));
        }

        ModelState.AddModelError("", result.ErrorMessage ?? "创建失败");
        viewModel.RepositoryList = await GetRepositoryListAsync();
        {
            var (ip, configured) = await GetSpdBindLocalIpAsync();
            viewModel.SpdBindLocalIp = ip;
            viewModel.IsSpdBindLocalIpConfigured = configured;
        }
        return View(viewModel);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var group = await _cabinetService.GetCabinetGroupByIdAsync(id);
        if (group == null)
            return NotFound();

        var (ip, configured) = await GetSpdBindLocalIpAsync();
        var viewModel = new CabinetGroupEditViewModel
        {
            CabinetGroup = group,
            RepositoryList = await GetRepositoryListAsync(group.RpId),
            SpdBindLocalIp = ip,
            IsSpdBindLocalIpConfigured = configured
        };
        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(CabinetGroupEditViewModel viewModel)
    {
        if (!ModelState.IsValid)
        {
            viewModel.RepositoryList = await GetRepositoryListAsync(viewModel.CabinetGroup.RpId);
            var (ip, configured) = await GetSpdBindLocalIpAsync();
            viewModel.SpdBindLocalIp = ip;
            viewModel.IsSpdBindLocalIpConfigured = configured;
            return View(viewModel);
        }

        // 如果选择了仓库，自动填充仓库名称
        if (viewModel.CabinetGroup.RpId > 0)
        {
            var repo = await _context.RepositoryTrees.FirstOrDefaultAsync(r => r.RpId == viewModel.CabinetGroup.RpId);
            if (repo != null)
                viewModel.CabinetGroup.BindRepName = repo.Name;
        }
        else
        {
            viewModel.CabinetGroup.BindRepName = null;
        }

        var result = await _cabinetService.UpdateCabinetGroupAsync(viewModel.CabinetGroup);
        if (result.IsSuccess)
        {
            TempData["Success"] = "货架组更新成功";
            return RedirectToAction(nameof(Index));
        }

        ModelState.AddModelError("", result.ErrorMessage ?? "更新失败");
        viewModel.RepositoryList = await GetRepositoryListAsync(viewModel.CabinetGroup.RpId);
        {
            var (ip, configured) = await GetSpdBindLocalIpAsync();
            viewModel.SpdBindLocalIp = ip;
            viewModel.IsSpdBindLocalIpConfigured = configured;
        }
        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _cabinetService.DeleteCabinetGroupAsync(id);
        if (result.IsSuccess)
            TempData["Success"] = "货架组删除成功";
        else
            TempData["Error"] = result.ErrorMessage;

        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// 获取 SPD 仓库下拉列表
    /// </summary>
    private async Task<List<SelectListItem>> GetRepositoryListAsync(int selectedRpId = 0)
    {
        var repos = await _context.RepositoryTrees
            .OrderBy(r => r.Name)
            .ToListAsync();

        var list = new List<SelectListItem>
        {
            new SelectListItem { Value = "0", Text = "-- 请选择仓库 --" }
        };

        list.AddRange(repos.Select(r => new SelectListItem
        {
            Value = r.RpId.ToString(),
            Text = $"{r.Name} ({r.Code})",
            Selected = r.RpId == selectedRpId
        }));

        return list;
    }
}
