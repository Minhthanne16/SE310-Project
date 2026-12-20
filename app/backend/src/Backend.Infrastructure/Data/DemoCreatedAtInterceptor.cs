using Backend.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Backend.Infrastructure.Data;

// Chỉ đăng ký khi bật giờ giả lập: bản ghi mới còn giữ CreatedAt mặc định (giờ thật, xem BaseEntity)
// được dời theo giờ giả để mốc thời gian hiển thị khớp với ngày đang demo.
public sealed class DemoCreatedAtInterceptor(TimeProvider clock) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Shift(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Shift(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Shift(DbContext? context)
    {
        if (context is null) return;
        var real = DateTime.UtcNow;
        var offset = clock.GetUtcNow().UtcDateTime - real;
        if (offset.Duration() < TimeSpan.FromMinutes(1)) return;
        foreach (var entry in context.ChangeTracker.Entries<BaseEntity>())
        {
            // Giá trị đã gán theo đồng hồ giả (CreatedAt = now) thì lệch xa giờ thật, giữ nguyên.
            if (entry.State == EntityState.Added && (entry.Entity.CreatedAt - real).Duration() < TimeSpan.FromMinutes(10))
                entry.Entity.CreatedAt += offset;
        }
    }
}

// Chỗ đệm khi giờ giả lập tắt.
public sealed class NoopInterceptor : SaveChangesInterceptor;
