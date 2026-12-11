using Athathi.Models.Enums;
using Athathi.Services.Implementations;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Athathi.Tests.Services;

public class StockServiceTests
{
    [Fact]
    public async Task Reserve_takes_the_pieces_off_the_shelf_and_release_puts_them_back()
    {
        await using var db = TestDb.Create();
        var (_, variant, order) = TestDb.SeedPurchasedProduct(db, Guid.NewGuid());
        var service = new StockService(db);

        var id = await service.ReserveAsync(order.Id, variant.Id, 2);

        var afterReserve = await db.ProductVariants.FirstAsync(v => v.Id == variant.Id);
        Assert.Equal(3, afterReserve.StockQuantity);
        Assert.Equal(StockReservationStatus.Active, (await db.StockReservations.FirstAsync(r => r.Id == id)).Status);

        await service.ReleaseAsync(id);

        var afterRelease = await db.ProductVariants.FirstAsync(v => v.Id == variant.Id);
        Assert.Equal(5, afterRelease.StockQuantity);
    }

    [Fact]
    public async Task Reserve_fails_when_there_are_not_enough_pieces()
    {
        await using var db = TestDb.Create();
        var (_, variant, order) = TestDb.SeedPurchasedProduct(db, Guid.NewGuid());
        var service = new StockService(db);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ReserveAsync(order.Id, variant.Id, 6));

        var unchanged = await db.ProductVariants.FirstAsync(v => v.Id == variant.Id);
        Assert.Equal(5, unchanged.StockQuantity);
    }
}
