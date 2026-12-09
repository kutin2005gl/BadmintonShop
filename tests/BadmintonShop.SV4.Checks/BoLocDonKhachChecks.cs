using BadmintonShop.Core.Services;
using BadmintonShop.Desktop;

// Bo loc don hang va khach hang theo mockup (plan muc 5), khong can CSDL
internal static partial class Program
{
    private static void BoLocDonKhachUnit()
    {
        var homNay = new DateTime(2026, 12, 9);
        Test("LD01 khoang ngay nhanh: hom nay / 7 ngay / thang nay / thang truoc / tuy chon", () =>
        {
            Eq((homNay, homNay), KhoangNgayLoc.Khoang(KhoangNgay.HomNay, homNay)!.Value);
            Eq((new DateTime(2026, 12, 3), homNay), KhoangNgayLoc.Khoang(KhoangNgay.BayNgay, homNay)!.Value);
            Eq((new DateTime(2026, 12, 1), homNay), KhoangNgayLoc.Khoang(KhoangNgay.ThangNay, homNay)!.Value);
            Eq((new DateTime(2026, 11, 1), new DateTime(2026, 11, 30)), KhoangNgayLoc.Khoang(KhoangNgay.ThangTruoc, homNay)!.Value);
            True(KhoangNgayLoc.Khoang(KhoangNgay.TatCa, homNay) == null);
            Eq("7 ngày qua: 03/12/2026 – 09/12/2026", KhoangNgayLoc.MoTa(KhoangNgay.BayNgay, homNay));
            Eq("Mọi thời gian", KhoangNgayLoc.MoTa(KhoangNgay.TatCa, homNay));
            True(KhoangNgayLoc.Khop(KhoangNgay.BayNgay, new DateTime(2026, 12, 3, 23, 59, 0), homNay));
            True(!KhoangNgayLoc.Khop(KhoangNgay.BayNgay, new DateTime(2026, 12, 2, 23, 59, 0), homNay));
            True(KhoangNgayLoc.Khop(KhoangNgay.TuyChon, new DateTime(2020, 1, 1), homNay, null, new DateTime(2020, 1, 1)));
        });
        Test("LD02 bo loc don: trang thai Lay/Tru, tong tien tu-den, thanh toan, chip", () =>
        {
            var l = new LocDonHang(); l.TrangThai.Add("Chờ xác nhận"); l.TrangThai.Add("Đang giao");
            bool K(string tt = "Chờ xác nhận", decimal tien = 2_000_000, bool tra = false, int truocNgay = 1) => l.Khop(homNay.AddDays(-truocNgay), tt, tien, tra, homNay);
            True(K()); True(K("Đang giao")); True(!K("Hoàn thành"));
            l.TruTrangThai = true; True(!K()); True(K("Hoàn thành"));
            l.XoaHet(); l.TongTien.Duoi = 1_000_000; l.TongTien.Tren = 5_000_000;
            True(K(tien: 1_000_000)); True(K(tien: 5_000_000)); True(!K(tien: 999_999));
            l.TongTien.DuoiNghiem = true; True(!K(tien: 1_000_000));
            l.XoaHet(); l.DaThanhToan = true; True(K("Hoàn thành")); True(K(tra: true)); True(!K());
            l.DaThanhToan = false; True(K()); True(!K("Hoàn thành"));
            l.NgayDat = KhoangNgay.BayNgay; True(!K(truocNgay: 7)); Eq(2, l.SoDieuKien);
            var chip = l.CacDieuKien(x => x.ToString("N0")); Eq("Ngày đặt: 7 ngày", chip[0].Nhan); Eq("Thanh toán: chưa thanh toán", chip[1].Nhan);
            chip[0].Bo(); Eq(1, l.SoDieuKien); Eq(KhoangNgay.TatCa, l.NgayDat);
        });
        Test("LD03 bo loc khach: tinh/thanh, email that, SDT, chi tieu, so don", () =>
        {
            Eq("TP.HCM", LocKhach.TinhThanh("12 Lê Lợi, Q.1, TP.HCM")); Eq("TP.HCM", LocKhach.TinhThanh("Quận 1, Hồ Chí Minh"));
            Eq("TP.HCM", LocKhach.TinhThanh("Q.3, TP. Hồ Chí Minh")); Eq("Hà Nội", LocKhach.TinhThanh("Cầu Giấy, Hà Nội"));
            Eq("Đà Nẵng", LocKhach.TinhThanh("Đà Nẵng")); Eq(LocKhach.ChuaCoTinh, LocKhach.TinhThanh(null)); Eq(LocKhach.ChuaCoTinh, LocKhach.TinhThanh(" , "));
            Eq("Hà Nội", LocKhach.TinhThanh("12 Kim Mã, hà nội")); Eq("Hà Nội", LocKhach.TinhThanh("Ba Đình, Ha Noi, Việt Nam"));
            Eq("TP.HCM", LocKhach.TinhThanh("Q.1, TP. Hồ Chí Minh".Normalize(System.Text.NormalizationForm.FormD)));
            Eq("TP.HCM", LocKhach.TinhThanh("Q.1, Thành phố Hồ Chí Minh, VN")); Eq("Đà Nẵng", LocKhach.TinhThanh("Hải Châu, đà nẵng"));
            Eq("Đà Nẵng", LocKhach.TinhThanh("Hải Châu, TP. Đà Nẵng")); Eq("Bình Dương", LocKhach.TinhThanh("Thủ Dầu Một, tỉnh bình dương"));
            Eq(LocKhach.ChuaCoTinh, LocKhach.TinhThanh("Việt Nam"));
            True(LocKhach.CoEmailThat("a@b.vn")); True(!LocKhach.CoEmailThat("0901@khach.invalid")); True(!LocKhach.CoEmailThat(" "));
            var l = new LocKhach(); l.Tinh.Add("TP.HCM"); l.Tinh.Add("Hà Nội");
            bool K(string? dc = "Q.1, TP.HCM", string? email = "a@b.vn", string? sdt = "0901", decimal mua = 0, int don = 0) => l.Khop(dc, homNay, email, sdt, mua, don, homNay);
            True(K()); True(K("Cầu Giấy, Hà Nội")); True(!K("Đà Nẵng")); l.TruTinh = true; True(K("Đà Nẵng")); True(!K());
            l.XoaHet(); l.CoEmail = false; True(K(email: "x@khach.invalid")); True(!K());
            l.XoaHet(); l.CoSdt = true; True(!K(sdt: null)); l.CoSdt = false; True(K(sdt: ""));
            l.XoaHet(); l.SoDon.Duoi = 3; True(K(don: 3)); True(!K(don: 2)); l.ChiTieu.Tren = 1_000_000; l.ChiTieu.TrenNghiem = true; True(!K(don: 3, mua: 1_000_000));
            Eq(2, l.SoDieuKien); Eq("Số đơn hoàn thành: ≥ 3", l.CacDieuKien(x => x.ToString("N0"))[1].Nhan);
        });
        Test("LD04 cua so Bo loc don hang / khach hang dung duoc va dem", () =>
        {
            var d = new LocDonHang { NgayDat = KhoangNgay.BayNgay }; d.TrangThai.Add("Chờ xác nhận");
            ChupBoLoc(new FrmLocDonHang(d, QuyTacBanHang.TrangThaiDon, x => x.NgayDat == KhoangNgay.BayNgay ? 18 : 0), "Xem 18 đơn", "bo-loc-don-hang.png");
            var k = new LocKhach(); k.Tinh.Add("TP.HCM"); k.SoDon.Duoi = 3;
            ChupBoLoc(new FrmLocKhachHang(k, ["Hà Nội", "TP.HCM", LocKhach.ChuaCoTinh], x => x.SoDon.Duoi == 3 ? 12 : 0), "Xem 12 khách", "bo-loc-khach-hang.png");
            // mockup: "Trừ" tô chip đỏ; mốc dưới > mốc trên thì báo lỗi đỏ và khóa nút "Xem"
            var tru = new LocKhach { TruTinh = true }; tru.Tinh.Add("Hà Nội"); tru.ChiTieu.Duoi = 5_000_000; tru.ChiTieu.Tren = 1_000_000;
            ChupBoLoc(new FrmLocKhachHang(tru, ["Hà Nội", "TP.HCM"], _ => 7), "Xem khách", "bo-loc-khach-hang-loi.png");
            using (var kh = new FrmLocKhachHang(tru, ["Hà Nội", "TP.HCM"], _ => 7))
                True(Tim(kh).Any(c => c is Button b && b.Text == "Xem khách" && !b.Enabled) && Tim(kh).Any(c => c is Label l && l.Text == "Mốc dưới phải nhỏ hơn mốc trên."));
            // mốc nhanh Tổng tiền: bấm "2 – 5 triệu" điền 2 ô (từ 2.000.000, bé hơn 5.000.000); gõ đúng số mốc khác thì mốc đó sáng
            using (var dm = new FrmLocDonHang(new LocDonHang(), QuyTacBanHang.TrangThaiDon, x => x.TongTien.Duoi == 2_000_000 && x.TongTien.Tren == 5_000_000 && x.TongTien.TrenNghiem ? 30 : 5))
            {
                RadioButton Moc(string s) => Tim(dm).OfType<RadioButton>().Single(r => r.Text == s);
                var o = Tim(dm).OfType<TextBox>().ToArray();
                Moc("2 – 5 triệu").Checked = true;
                Eq("2.000.000", o[0].Text); Eq("5.000.000", o[1].Text); True(Moc("2 – 5 triệu").Checked);
                True(Tim(dm).Any(c => c is Button b && b.Text == "Xem 30 đơn"));
                o[0].Text = ""; o[1].Text = "1000000"; True(Moc("Dưới 1 triệu").Checked && !Moc("2 – 5 triệu").Checked);
                o[1].Text = "1500000"; True(!Tim(dm).OfType<RadioButton>().Any(r => r.Text.Contains("triệu") && r.Checked));
            }
            ChupBoLoc(new FrmLocDonHang(new LocDonHang { TongTien = { Duoi = 2_000_000, Tren = 5_000_000, TrenNghiem = true } }, QuyTacBanHang.TrangThaiDon, _ => 30), "Xem 30 đơn", "bo-loc-don-hang-moc.png");
            // "Xóa bộ lọc" đưa về mặc định và đếm lại
            using var f = new FrmLocDonHang(d, QuyTacBanHang.TrangThaiDon, x => x.SoDieuKien);
            f.XoaBoLoc(); Eq(0, f.KetQua.SoDieuKien); True(Tim(f).Any(c => c is Button b && b.Text == "Không có đơn nào khớp" && !b.Enabled)); Eq(2, d.SoDieuKien);
        });
    }

    private static void ChupBoLoc(Form f, string chuNut, string tep)
    {
        using (f)
        {
            f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-4000, -4000); f.ShowInTaskbar = false; f.Show(); Application.DoEvents();
            True(Tim(f).Any(c => c is Button b && b.Text == chuNut));
            using var bmp = new Bitmap(f.Width, f.Height); f.DrawToBitmap(bmp, new Rectangle(Point.Empty, f.Size));
            bmp.Save(Path.Combine(output, tep)); f.Close();
        }
    }
}
