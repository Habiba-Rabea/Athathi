using System.Globalization;
using System.Security.Claims;
using Athathi.Data;
using Athathi.Models.Entities.Shipping;
using Athathi.Models.Enums;
using Athathi.Models.ViewModels.Vendor;
using Athathi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;

namespace Athathi.Areas.Vendor.Controllers;

// Vendor > My store: edit the details, the logo, and governorate shipping rates that customers see.
[Area("Vendor")]
[Authorize(Roles = nameof(UserRole.Vendor))]
public class StoreController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IVendorService _vendors;
    private readonly IStringLocalizer<SharedResource> _t;

    public StoreController(ApplicationDbContext db, IVendorService vendors, IStringLocalizer<SharedResource> t)
    {
        _db = db;
        _vendors = vendors;
        _t = t;
    }

    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();

        return View(new VendorStoreViewModel
        {
            StoreName = vendor.StoreName,
            Description = vendor.Description,
            Phone = vendor.Phone,
            Address = vendor.Address,
            LogoUrl = vendor.LogoUrl
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(VendorStoreViewModel model, IFormFile? logo)
    {
        if (!ModelState.IsValid) return View(model);

        var errors = await _vendors.UpdateStoreAsync(CurrentUserId, model, logo);
        if (errors.Count > 0)
        {
            foreach (var e in errors) ModelState.AddModelError(string.Empty, e);
            return View(model);
        }

        TempData["Success"] = _t["Store details saved."].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ShippingRates()
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();

        var isArabic = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ar";

        var governorates = await _db.Governorates.AsNoTracking()
            .Where(g => g.IsActive)
            .OrderBy(g => g.SortOrder)
            .ThenBy(g => isArabic ? g.NameAr : g.NameEn)
            .ToListAsync();

        var existingRates = await _db.VendorShippingRates.AsNoTracking()
            .Where(r => r.VendorProfileId == vendor.Id)
            .ToDictionaryAsync(r => r.GovernorateId);

        var vm = new VendorShippingRatesViewModel
        {
            Rates = governorates.Select(g =>
            {
                existingRates.TryGetValue(g.Id, out var rate);
                return new GovernorateShippingRateRowViewModel
                {
                    GovernorateId = g.Id,
                    GovernorateName = isArabic ? g.NameAr : g.NameEn,
                    Price = rate?.ShippingFee ?? 0m,
                    IsEnabled = rate?.IsSupported ?? true,
                    EstimatedDays = rate?.EstimatedDays
                };
            }).ToList()
        };

        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ShippingRates(VendorShippingRatesViewModel model)
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();

        if (!ModelState.IsValid)
            return View(model);

        var validGovIds = await _db.Governorates.AsNoTracking()
            .Select(g => g.Id)
            .ToHashSetAsync();

        var existingRates = await _db.VendorShippingRates
            .Where(r => r.VendorProfileId == vendor.Id)
            .ToDictionaryAsync(r => r.GovernorateId);

        var now = DateTime.UtcNow;

        foreach (var row in model.Rates)
        {
            if (!validGovIds.Contains(row.GovernorateId)) continue;
            var price = Math.Max(0m, row.Price);

            if (existingRates.TryGetValue(row.GovernorateId, out var entity))
            {
                entity.ShippingFee = price;
                entity.IsSupported = row.IsEnabled;
                entity.EstimatedDays = row.EstimatedDays;
                entity.UpdatedAt = now;
            }
            else
            {
                _db.VendorShippingRates.Add(new VendorShippingRate
                {
                    VendorProfileId = vendor.Id,
                    GovernorateId = row.GovernorateId,
                    ShippingFee = price,
                    IsSupported = row.IsEnabled,
                    EstimatedDays = row.EstimatedDays,
                    CreatedAt = now,
                    UpdatedAt = now
                });
            }
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = _t["Shipping rates saved."].Value;
        return RedirectToAction(nameof(ShippingRates));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddGovernorate(
        string nameAr,
        string nameEn,
        decimal shippingFee = 0m,
        int? estimatedDays = null,
        bool isSupported = true)
    {
        var vendor = await _vendors.GetByUserAsync(CurrentUserId);
        if (vendor is null) return NotFound();

        nameAr = (nameAr ?? string.Empty).Trim();
        nameEn = (nameEn ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(nameAr) && string.IsNullOrWhiteSpace(nameEn))
        {
            TempData["Error"] = _t["Please enter at least one governorate name."].Value;
            return RedirectToAction(nameof(ShippingRates));
        }

        if (string.IsNullOrWhiteSpace(nameAr)) nameAr = nameEn;
        if (string.IsNullOrWhiteSpace(nameEn)) nameEn = nameAr;

        var gov = await _db.Governorates.FirstOrDefaultAsync(g =>
            g.NameAr.ToLower() == nameAr.ToLower() ||
            g.NameEn.ToLower() == nameEn.ToLower());

        var now = DateTime.UtcNow;

        if (gov is null)
        {
            var maxSort = await _db.Governorates.Select(g => (int?)g.SortOrder).MaxAsync() ?? 0;
            gov = new Governorate
            {
                NameAr = nameAr,
                NameEn = nameEn,
                SortOrder = maxSort + 1,
                IsActive = true
            };
            _db.Governorates.Add(gov);
            await _db.SaveChangesAsync();
        }
        else if (!gov.IsActive)
        {
            gov.IsActive = true;
        }

        var fee = Math.Max(0m, shippingFee);
        var rate = await _db.VendorShippingRates.FirstOrDefaultAsync(r =>
            r.VendorProfileId == vendor.Id && r.GovernorateId == gov.Id);

        if (rate is null)
        {
            _db.VendorShippingRates.Add(new VendorShippingRate
            {
                VendorProfileId = vendor.Id,
                GovernorateId = gov.Id,
                ShippingFee = fee,
                EstimatedDays = estimatedDays,
                IsSupported = isSupported,
                CreatedAt = now,
                UpdatedAt = now
            });
        }
        else
        {
            rate.ShippingFee = fee;
            rate.EstimatedDays = estimatedDays;
            rate.IsSupported = isSupported;
            rate.UpdatedAt = now;
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = _t["Governorate shipping rate saved."].Value;
        return RedirectToAction(nameof(ShippingRates));
    }
}
