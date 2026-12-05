
using BadmintonShop.Web.Services;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Services;
using BadmintonShop.Web.Infrastructure;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

// OTP mô phỏng
builder.Services.AddSingleton<OtpService>();
builder.Services.AddSingleton<DanhMucCongKhai>();

// Kết nối SQL Server
DbHelper.ConnectionString =
    builder.Configuration.GetConnectionString("BadmintonShop")!;

// MVC
// Email xac nhan don (SV3): cau hinh muc "Email" (mat khau dat bang user-secrets); thieu cau hinh thi bo qua gui mail
BadmintonShop.Core.Services.EmailService.CauHinh =
    builder.Configuration.GetSection("Email").Get<BadmintonShop.Core.Services.EmailCauHinh>() ?? new();

// Add services to the container.
builder.Services.AddControllersWithViews(o => ThongBaoMvcTiengViet.Ap(o.ModelBindingMessageProvider));

// SEC-02: ngoài Development cookie đăng nhập / session / antiforgery chỉ gửi qua HTTPS
bool cookieChiHttps = !builder.Environment.IsDevelopment();

// Xác thực khách hàng
builder.Services.AddXacThucKhachHang(cookieChiHttps);

// SEC-01: giới hạn số lần POST đăng nhập / đăng ký / OTP theo IP (429 + thông báo tiếng Việt)
builder.Services.AddGioiHanXacThuc();

// Session
builder.Services.AddDistributedMemoryCache();

builder.Services.AddSession(o =>
{
    o.IdleTimeout = TimeSpan.FromHours(2);
    o.Cookie.Name = "BadmintonShop.Session";
    o.Cookie.HttpOnly = true;
    o.Cookie.IsEssential = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = cookieChiHttps ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
});

var app = builder.Build();

// CDX-15: lỗi CSDL không rõ nguyên nhân chỉ ghi chi tiết vào nhật ký máy chủ, người dùng chỉ thấy thông báo chung + mã lỗi
LoiCsdl.DungChoKhachWeb = true; // Web: thong bao than thien cho khach
LoiCsdl.GhiNhatKy = (ex, maLoi) => app.Logger.LogError(ex, "Loi CSDL ma {MaLoi}", maLoi);

// SEC-02: header bảo mật cho mọi phản hồi (đặt đầu pipeline để cả file tĩnh / trang lỗi đều có)
app.UseHeaderBaoMat(app.Environment.IsDevelopment());

// Xử lý lỗi
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// WEB-02: 404/403... không có nội dung thì chạy lại vào trang thân thiện có layout (giữ nguyên mã trạng thái)
app.UseStatusCodePagesWithReExecute("/Home/TrangLoi", "?ma={0}");

app.UseHttpsRedirection();

// File tĩnh trong wwwroot
app.UseStaticFiles();

// Hình ảnh sản phẩm dùng chung Web và Desktop
var mediaRoot = KhoAnhSanPham.ThuMucGoc;
Console.WriteLine("THU MUC ANH SAN PHAM: " + mediaRoot);
System.Diagnostics.Debug.WriteLine(
    "THU MUC ANH SAN PHAM: " + mediaRoot
);

// Tạo thư mục products nếu chưa tồn tại
Directory.CreateDirectory(
    Path.Combine(mediaRoot, "products")
);

// Phục vụ ảnh từ thư mục MediaRoot qua /media
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(mediaRoot),
    RequestPath = "/media"
});

app.UseRouting();

app.UseRateLimiter();

app.UseSession();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
