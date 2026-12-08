using Loc = BadmintonShop.Core.Services.LocSanPham;
using BadmintonShop.Desktop;

// Bo loc san pham theo mockup (plan muc 2), khong can CSDL
internal static partial class Program
{
    // TV1: gia lon hon / be hon, danh muc va thuong hieu Lay / Tru, ton kho tu - den, dang ban
    private static void BoLocSanPhamUnit()
    {
        bool K(Loc l, string dm = "Vợt", string? th = "Yonex", decimal gia = 300000, int ton = 10, string tt = "Đang bán") => l.Khop(dm, th, gia, ton, tt);
        Test("F01 bo loc: doc o so co dau ngan nghin, trong = khong gioi han", () =>
        {
            Eq(1500000m, Loc.DocSo("1.500.000")!.Value); Eq(0m, Loc.DocSo("0")!.Value);
            True(Loc.DocSo("") == null); True(Loc.DocSo(" ") == null);
        });
        Test("F02 bo loc: gia lon hon / tu / be hon / den, mot o trong", () =>
        {
            var l = new Loc { GiaDuoi = 200000, GiaTren = 400000 };
            True(K(l)); True(!K(l, gia: 200000)); True(!K(l, gia: 400000));
            l.GiaDuoiNghiem = false; l.GiaTrenNghiem = false; True(K(l, gia: 200000)); True(K(l, gia: 400000));
            l.GiaTren = null; True(K(l, gia: 9_000_000)); Eq(1, l.SoDieuKien);
        });
        Test("F03 bo loc: danh muc / thuong hieu Lay va Tru", () =>
        {
            var l = new Loc(); l.DanhMuc.Add("Vợt"); l.DanhMuc.Add("Giày");
            True(K(l)); True(!K(l, dm: "Cầu"));
            l.TruDanhMuc = true; True(!K(l)); True(K(l, dm: "Cầu"));
            var t = new Loc(); t.ThuongHieu.Add(""); True(K(t, th: null)); True(!K(t));
        });
        Test("F04 bo loc: ton kho tu - den, dang ban, xoa het", () =>
        {
            var l = new Loc { TonDuoi = 5, TonTren = 10, DangBan = false };
            True(!K(l)); True(K(l, tt: "Ngừng bán")); True(K(l, ton: 5, tt: "Ngừng bán")); True(!K(l, ton: 11, tt: "Ngừng bán"));
            Eq(2, l.SoDieuKien); var c = l.SaoChep(); l.XoaHet(); Eq(0, l.SoDieuKien); Eq(2, c.SoDieuKien); True(K(l));
        });
        Test("F05 cua so Bo loc san pham dung duoc va dem san pham khop", () =>
        {
            var l = new Loc { GiaDuoi = 200000 };
            using var f = new FrmLocSanPham(l, ["Vợt", "Cầu"], ["Yonex", ""], x => x.GiaDuoi == 200000 ? 9 : 0);
            f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-4000, -4000); f.ShowInTaskbar = false; f.Show(); Application.DoEvents();
            True(Tim(f).Any(c => c is Button b && b.Text == "Xem 9 sản phẩm"));
            using var bmp = new Bitmap(f.Width, f.Height); f.DrawToBitmap(bmp, new Rectangle(Point.Empty, f.Size));
            bmp.Save(Path.Combine(output, "bo-loc-san-pham.png")); f.Close();
        });
    }
    private static IEnumerable<Control> Tim(Control c) => c.Controls.Cast<Control>().SelectMany(x => Tim(x).Prepend(x));
}
