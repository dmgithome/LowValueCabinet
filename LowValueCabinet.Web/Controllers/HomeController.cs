using LowValueCabinet.Domain.Enums;
using LowValueCabinet.Infrastructure.Data;
using LowValueCabinet.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace LowValueCabinet.Web.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _context;
    private readonly ILogger<HomeController> _logger;

    public HomeController(
        AppDbContext context,
        ILogger<HomeController> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        ViewData["CabinetGroupCount"] = await _context.CabinetGroups
            .AsNoTracking()
            .CountAsync();
        ViewData["CabinetCount"] = await _context.Cabinets
            .AsNoTracking()
            .CountAsync();
        ViewData["WeightCount"] = await _context.Weights
            .AsNoTracking()
            .CountAsync();
        ViewData["GoodsCount"] = await _context.Goods
            .AsNoTracking()
            .CountAsync();
        ViewData["PendingApplyCount"] = await _context.ApplyOrders
            .AsNoTracking()
            .CountAsync(a => a.State == ApplyOrderState.Pending);
        ViewData["AlertCount"] = await _context.MonitoringItems
            .AsNoTracking()
            .CountAsync(m => m.Severity != Severity.Normal);
        ViewData["EnabledWeightCount"] = await _context.Weights
            .AsNoTracking()
            .CountAsync(w => w.State);

        var recentOrders = await _context.ApplyOrders
            .AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .Take(5)
            .Select(a => new
            {
                a.Id,
                a.Code,
                a.CabinetGroupId,
                a.State,
                a.CreatedAt
            })
            .ToListAsync();

        ViewData["RecentOrders"] = recentOrders
            .Select(a => (a.Id, a.Code, a.CabinetGroupId, a.State, a.CreatedAt))
            .ToList();

        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
