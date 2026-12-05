using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace BadmintonShop.Web.Infrastructure;

/// <summary>
/// SEC-01 / SEC-02: gioi han so lan goi theo IP cho cac POST dang nhap - dang ky - OTP, va them header bao mat cho moi phan hoi.
/// Dung chung cho Program.cs va kiem thu (kiem thu dung chinh cac ham nay, khong tu viet lai).
/// </summary>
public static class BaoMatWeb
{
    /// <summary>Ten chinh sach gioi han; gan bang [EnableRateLimiting(BaoMatWeb.ChinhSachXacThuc)] len action POST.</summary>
    public const string ChinhSachXacThuc = "xac-thuc";

    // TV1: dang ky bo gioi han toc do theo IP (mac dinh 20 luot POST xac thuc / phut / IP); vuot thi tra 429 kem thong bao tieng Viet
    public static IServiceCollection AddGioiHanXacThuc(this IServiceCollection services, int soLuot = 20, TimeSpan? cuaSo = null)
    {
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(ChinhSachXacThuc, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "khong-ro-ip",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = soLuot,
                    Window = cuaSo ?? TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));
            o.OnRejected = async (ctx, ct) =>
            {
                var giay = ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var cho) ? (int)Math.Ceiling(cho.TotalSeconds) : 60;
                ctx.HttpContext.Response.Headers.RetryAfter = giay.ToString();
                ctx.HttpContext.Response.ContentType = "text/html; charset=utf-8";
                await ctx.HttpContext.Response.WriteAsync(
                    "<!DOCTYPE html><html lang=\"vi\"><head><meta charset=\"utf-8\"><title>Thao tác quá nhanh</title></head><body style=\"font-family:sans-serif;max-width:32rem;margin:4rem auto;padding:0 1rem\">"
                    + $"<h1>Bạn thao tác quá nhanh</h1><p>Có quá nhiều yêu cầu đăng nhập / đăng ký / xác thực từ địa chỉ của bạn. Vui lòng thử lại sau {giay} giây.</p>"
                    + "<p><a href=\"/\">Về trang chủ</a></p></body></html>", ct);
            };
        });
        return services;
    }

    // TV1: them header bao mat cho moi phan hoi: nosniff, Referrer-Policy va CSP tuong thich giao dien hien tai (xem ghi chu ben duoi)
    public static IApplicationBuilder UseHeaderBaoMat(this IApplicationBuilder app, bool moiTruongPhatTrien = false)
    {
        // Giao dien hien co con <script> / <style> / onsubmit inline nen script-src, style-src phai giu 'unsafe-inline'.
        // Phan con lai chan het: chi tai tu chinh site + Google Fonts (CSS/font) + anh minh hoa images.unsplash.com.
        // Development them ws:/wss: cho browser-refresh / hot reload.
        var csp = "default-src 'self'; "
                + "script-src 'self' 'unsafe-inline'; "
                + "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; "
                + "font-src 'self' https://fonts.gstatic.com data:; "
                + "img-src 'self' data: blob: https://images.unsplash.com; "
                + "connect-src 'self'" + (moiTruongPhatTrien ? " ws: wss:" : "") + "; "
                + "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'self'";
        return app.Use(async (ctx, next) =>
        {
            // OnStarting: dat header ngay truoc khi phan hoi duoc gui, nen UseExceptionHandler (Response.Clear()) khong lam mat header cua trang 500
            ctx.Response.OnStarting(() =>
            {
                var h = ctx.Response.Headers;
                h["X-Content-Type-Options"] = "nosniff";
                h["Referrer-Policy"] = "strict-origin-when-cross-origin";
                h["Content-Security-Policy"] = csp;
                return Task.CompletedTask;
            });
            await next();
        });
    }
}
