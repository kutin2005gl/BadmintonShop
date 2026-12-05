using System.Data;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Services;
using BadmintonShop.Desktop;
using Microsoft.Data.SqlClient;

internal static partial class Program
{
    // TV1: Kiểm tra lọc khách theo nhóm, phủ định, cận, ngày và khách chưa mua.
    private static void CustomerAdvancedSearchChecks()
    {
        Test("A02 customer OR cities / grouped AND and NOT / zero purchases / relational boundaries", () =>
        {
            var table = new DataTable();
            table.Columns.Add("MaKH", typeof(int));
            table.Columns.Add("DiaChi", typeof(string));
            table.Columns.Add("NgayDangKy", typeof(DateTime));
            table.Columns.Add("TongMua", typeof(decimal));
            table.Columns.Add("SoDon", typeof(int));
            table.Columns.Add("TrangThai", typeof(bool));
            var ngay = new DateTime(2026, 1, 2, 14, 0, 0);
            table.Rows.Add(1, "Quận 5, TP.HCM", ngay, 100m, 1, true);
            table.Rows.Add(2, "Cầu Giấy, Hà Nội", ngay, 0m, 0, true);
            table.Rows.Add(3, "Quận 1, Hồ Chí Minh", ngay.AddDays(-1), 100m, 1, false);
            table.Rows.Add(4, "Đà Nẵng", ngay.AddDays(1), 200m, 2, true);
            table.Rows.Add(5, DBNull.Value, ngay, 0m, 0, true);

            // TV1: Lấy mã khách khớp với bộ điều kiện đã biên dịch.
            string Ids((Func<DataRow, bool> KiemTra, string MoTa) loc)
                => string.Join(",", table.AsEnumerable().Where(loc.KiemTra).Select(r => r["MaKH"]));

            var tp = new DieuKienLoc("DiaChi", LocNangCao.Chua, "tp.hcm");
            var hn = new DieuKienLoc("DiaChi", LocNangCao.Chua, "Hà Nội");
            var hcm = new DieuKienLoc("DiaChi", LocNangCao.Chua, "Hồ Chí Minh");
            var khongKhoa = new DieuKienLoc("TrangThai", "=", "Đã khóa", true);
            Eq("1,2,3", Ids(LocKhachHang.Tao(table, tp, hcm, "OR", ba: hn, noiNgoai: "OR")));
            var gopNhom = LocKhachHang.Tao(table, hcm, hn, "OR", ba: khongKhoa);
            Eq("2", Ids(gopNhom));
            Eq("(DiaChi chứa 'Hồ Chí Minh' OR DiaChi chứa 'Hà Nội') AND NOT TrangThai = 'Đã khóa'", gopNhom.MoTa);
            Eq("3,4,5", Ids(LocKhachHang.Tao(table, tp, hn, "OR", phuDinhNhom: true)));
            Eq("2", Ids(LocKhachHang.Tao(table, tp, hn, "OR", ba: new("SoDon", "=", "0"))));
            Eq("2,5", Ids(LocKhachHang.Tao(table, new("TongMua", "=", "0"))));
            Eq("1,2,5", Ids(LocKhachHang.Tao(table, new("NgayDangKy", "=", "02/01/2026"))));
            Eq("1,2,4,5", Ids(LocKhachHang.Tao(table, new("TrangThai", "!=", "Đã khóa"))));
            foreach (var (op, expected) in new[] { (">", "4"), (">=", "1,3,4"), ("=", "1,3"), ("!=", "2,4,5"), ("<", "2,5"), ("<=", "1,2,3,5") })
                Eq(expected, Ids(LocKhachHang.Tao(table, new("TongMua", op, "100"))));
            Reject(() => LocKhachHang.Tao(table, new("TrangThai", ">", "Đã khóa")));
        });
    }

    // TV1: Mở màn Khách hàng trên CSDL tạm, áp mẫu hai thành phố và đếm truy vấn phát sinh.
    private static void CustomerAdvancedSearchIntegrationChecks()
    {
        PhienDangNhap.BatDau(1, nv, "customer-search-check", "Demo", VaiTro.Admin);
        try
        {
            Test("DB-A02 customer form / HCM OR Hanoi preset / zero purchases / zero SQL while filtering", () =>
            {
                var db = new SqlConnectionStringBuilder(DbHelper.ConnectionString);
                True(dbTamDaTao.Any(d => d.Server == db.DataSource && d.Name == db.InitialCatalog));
                var ids = new List<int>();
                foreach (string? diaChi in new[] { "Quận 5, TP.HCM", "Quận 1, Hồ Chí Minh", "Cầu Giấy, Hà Nội", "Đà Nẵng", null })
                {
                    ids.Add(Convert.ToInt32(DbHelper.ExecuteScalar(
                        "INSERT KhachHang(HoTen,Email,MatKhau,DiaChi) VALUES(@ten,@email,'test-only',@diaChi); SELECT CAST(SCOPE_IDENTITY() AS int)",
                        new SqlParameter("@ten", "Khách thử lọc nâng cao"),
                        new SqlParameter("@email", $"loc-kh-{Guid.NewGuid():N}@example.com"),
                        new SqlParameter("@diaChi", (object?)diaChi ?? DBNull.Value))));
                }

                using var counter = new SqlCounter();
                using var form = new FrmKhachHang();
                form.Show();
                WaitUi(form);
                int truyVanBanDau = counter.Count;
                Eq(1, truyVanBanDau);
                var grid = Controls(form).OfType<DataGridView>().Single();
                var banDau = ((DataTable)grid.DataSource!).AsEnumerable().ToArray();
                int[] mongDoi = banDau.Where(r => r.Field<string>("DiaChi") is string dc
                    && (dc.Contains("TP.HCM", StringComparison.CurrentCultureIgnoreCase)
                        || dc.Contains("Hồ Chí Minh", StringComparison.CurrentCultureIgnoreCase)
                        || dc.Contains("Hà Nội", StringComparison.CurrentCultureIgnoreCase)))
                    .Select(r => r.Field<int>("MaKH")).Order().ToArray();

                Exception? loi = null;
                bool daApDung = false;
                using var timer = new System.Windows.Forms.Timer { Interval = 100 };
                timer.Tick += (_, _) =>
                {
                    var dialog = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.Owner == form);
                    if (dialog == null) return;
                    timer.Stop();
                    try
                    {
                        Eq("Lọc nâng cao khách hàng", dialog.Text);
                        Controls(dialog).OfType<Button>().Single(b => b.Text == "TP.HCM hoặc Hà Nội").PerformClick();
                        Controls(dialog).OfType<Button>().Single(b => b.Text == "Áp dụng").PerformClick();
                        daApDung = dialog.DialogResult == DialogResult.OK;
                    }
                    catch (Exception ex) { loi = ex; dialog.Close(); }
                };
                timer.Start();
                Controls(form).OfType<Button>().Single(b => b.Text == "Lọc nâng cao").PerformClick();
                timer.Stop();
                if (loi != null) throw loi;
                True(daApDung);
                WaitUi(form);

                var ketQua = ((DataTable)grid.DataSource!).AsEnumerable().ToArray();
                True(mongDoi.SequenceEqual(ketQua.Select(r => r.Field<int>("MaKH")).Order()));
                foreach (int id in ids.Take(3))
                {
                    var row = ketQua.Single(r => r.Field<int>("MaKH") == id);
                    Eq(0m, row.Field<decimal>("TongMua"));
                    Eq(0, row.Field<int>("SoDon"));
                }
                True(!ketQua.Any(r => ids.Skip(3).Contains(r.Field<int>("MaKH"))));
                True(Controls(form).OfType<Label>().Any(l => l.Visible && l.Text.Contains("OR DiaChi chứa 'Hà Nội'")));
                Eq(truyVanBanDau, counter.Count);
            });
        }
        finally { KetThucPhienTest(); }
    }
}
