using System.Data;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;
using BadmintonShop.Desktop;
using Microsoft.Data.SqlClient;

internal static partial class Program
{
    // TV1: kiểm tra số lần tải snapshot Tổng quan bằng nguồn dữ liệu và đồng hồ giả
    private static void TongQuanCacheUnit()
    {
        Test("C06 Tổng quan: mở lại, hết hạn, làm mới, revision và khóa cache", () =>
        {
            var now = new DateTimeOffset(2026, 12, 5, 9, 30, 0, TimeSpan.Zero);
            var day = now.Date;
            var scope = "test-db|user1|role1|r1";
            int calls = 0;
            var cache = new TongQuanService.BoNhoTongQuan(TimeSpan.FromMinutes(10), (ngay, _, _, _) =>
            {
                calls++;
                return new(ngay, 0, 0, 0, 0, 0, 0, new DataTable(), new DataTable(), [], 0, 0,
                    new Dictionary<string, int>());
            }, () => now);

            var first = cache.Lay(day, true, true, 7, scope);
            True(!first.DungLai); Eq(now, first.LucTai); Eq(1, calls);
            now = now.AddMinutes(9);
            var reopened = cache.Lay(day.AddHours(9), true, true, 7, scope);
            True(reopened.DungLai); True(ReferenceEquals(first.DuLieu, reopened.DuLieu));
            Eq(first.LucTai, reopened.LucTai); Eq(1, calls);
            now = now.AddMinutes(1);
            var expired = cache.Lay(day, true, true, 7, scope);
            True(!expired.DungLai); Eq(now, expired.LucTai); Eq(2, calls);

            now = now.AddMinutes(1);
            var refreshed = cache.Lay(day, true, true, 7, scope, lamMoi: true);
            True(!refreshed.DungLai); Eq(now, refreshed.LucTai); Eq(3, calls);
            Eq(refreshed.DuLieu, cache.Lay(day, true, true, 7, scope).DuLieu); Eq(3, calls);
            scope = "test-db|user1|role1|r2";
            True(!cache.Lay(day, true, true, 7, scope).DungLai); Eq(4, calls);
            True(!cache.Lay(day, true, true, 30, scope).DungLai); Eq(5, calls);
            True(!cache.Lay(day, false, true, 7, scope).DungLai); Eq(6, calls);
            True(!cache.Lay(day, true, false, 7, scope).DungLai); Eq(7, calls);
            True(!cache.Lay(day.AddDays(1), true, true, 7, scope).DungLai); Eq(8, calls);
            True(!cache.Lay(day, true, true, 7, "test-db|user2|role1|r2").DungLai); Eq(9, calls);
        });
    }

    // TV1: đếm lệnh SQL của màn Tổng quan khi mở lại, làm mới, ghi dữ liệu và hết hạn
    private static void TongQuanCacheIntegration()
    {
        var database = new SqlConnectionStringBuilder(DbHelper.ConnectionString).InitialCatalog;
        if (!database.StartsWith(TienToDbTest, StringComparison.Ordinal))
            throw new InvalidOperationException("Kiểm tra Tổng quan cần CSDL kiểm thử riêng.");

        PhienDangNhap.BatDau(1, nv, "tong-quan-check", "Kiểm tra Tổng quan", VaiTro.Admin);
        try
        {
            Test("DB-C06 Tổng quan: mở lại, làm mới và ghi dữ liệu", () =>
            {
                var hoaDon = new HoaDonRepository();
                var phieuNhap = new PhieuNhapRepository();
                NhapKho();
                int donCho = Online();
                using var counter = new SqlCounter();
                using (var first = new FrmTongQuan())
                {
                    first.Show(); WaitUi(first);
                    True(!TrangThaiTongQuan(first).EndsWith(" (dùng lại bộ nhớ)", StringComparison.Ordinal));
                    first.Close();
                }
                int initial = counter.Count;
                True(initial > 0);

                using var form = new FrmTongQuan();
                form.Show(); WaitUi(form);
                Eq(initial, counter.Count);
                True(TrangThaiTongQuan(form).EndsWith(" (dùng lại bộ nhớ)", StringComparison.Ordinal));
                form.NutTieuDe.OfType<Button>().Single(b => b.Text == "Làm mới").PerformClick();
                WaitUi(form);
                Eq(initial * 2, counter.Count);
                True(!TrangThaiTongQuan(form).EndsWith(" (dùng lại bộ nhớ)", StringComparison.Ordinal));

                MoLaiSauGhi(NhapKho);
                MoLaiSauGhi(() => hoaDon.ThanhToanPOS(nv, Cart(), 100, Guid.NewGuid()));
                MoLaiSauGhi(() => hoaDon.ChuyenTrangThai(donCho, "Chờ xác nhận", "Đã hủy", "Kiểm tra Tổng quan"));
                Ghi($"SQL Tổng quan: tải đầu={initial}, mở lại=0, làm mới và mỗi lần ghi={initial}");

                // TV1: nhập thêm tồn kho cho sản phẩm kiểm thử
                void NhapKho() => phieuNhap.Them(new PhieuNhap { MaNV = nv, MaNCC = ncc },
                    [new ChiTietPhieuNhap { MaSP = sp1, SoLuong = 10, DonGia = 70 }]);

                // TV1: ghi dữ liệu khi màn ẩn rồi chỉ đếm các lệnh SQL của lần mở lại
                void MoLaiSauGhi(Action ghi)
                {
                    form.Hide();
                    ghi();
                    int before = counter.Count;
                    form.Show(); WaitUi(form);
                    Eq(initial, counter.Count - before);
                    True(!TrangThaiTongQuan(form).EndsWith(" (dùng lại bộ nhớ)", StringComparison.Ordinal));
                }
            });

            Test("DB-C07 Tổng quan: hết hạn chạy lại SQL", () =>
            {
                var now = DateTimeOffset.Now;
                var day = now.Date;
                var cache = new TongQuanService.BoNhoTongQuan(TimeSpan.FromMinutes(10), TongQuanService.Tai, () => now);
                var scope = DbHelper.DauHieuDuLieu;
                using var counter = new SqlCounter();
                cache.Lay(day, true, true, 7, scope);
                int initial = counter.Count;
                True(initial > 0);
                now = now.AddMinutes(9);
                True(cache.Lay(day, true, true, 7, scope).DungLai); Eq(initial, counter.Count);
                now = now.AddMinutes(1);
                True(!cache.Lay(day, true, true, 7, scope).DungLai); Eq(initial * 2, counter.Count);
            });
        }
        finally { KetThucPhienTest(); }
    }

    // TV1: đọc dòng trạng thái snapshot trên màn Tổng quan
    private static string TrangThaiTongQuan(FrmTongQuan form)
        => Controls(form).OfType<Label>().Single(l => l.Text.StartsWith("Dữ liệu lúc ", StringComparison.Ordinal)).Text;
}
