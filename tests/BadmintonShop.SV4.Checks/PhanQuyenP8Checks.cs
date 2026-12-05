using System.Data;
using BadmintonShop.Core.DataAccess;
using BadmintonShop.Core.Models;
using BadmintonShop.Core.Services;
using Microsoft.Data.SqlClient;

// P8: SEC-04 chot phan quyen o tang Core cho ham ghi cua Desktop + CDX-12 duyet danh gia co dieu kien phien ban
internal static partial class Program
{
    // TV1: chay hanh dong voi phien nhan vien gia mang vai tro cho truoc, xong khoi phuc nguyen phien cu (ke ca co XacThucLai)
    private static void VoiVaiTroP8(string vaiTro, Action hanhDong)
    {
        var cu = (PhienDangNhap.MaTK, PhienDangNhap.MaNV, PhienDangNhap.TenDangNhap, PhienDangNhap.HoTen, PhienDangNhap.VaiTro, PhienDangNhap.CoTheXacThucLai);
        try { PhienDangNhap.BatDau(901, nv, "p8-" + vaiTro.ToLowerInvariant(), "P8 " + vaiTro, vaiTro); hanhDong(); }
        finally { PhienDangNhap.BatDau(cu.MaTK, cu.MaNV, cu.TenDangNhap, cu.HoTen, cu.VaiTro, cu.CoTheXacThucLai); }
    }

    // TV1: SEC-04 cac test cu mo phien bang tai khoan thuong roi gia lap "admin" doi vai tro / khoa / dat mat khau: chay thao tac do duoi phien Admin roi tra phien dang test
    private static void VoiAdminTest(Action hanhDong) => VoiVaiTroP8(VaiTro.Admin, hanhDong);

    // TV1: yeu cau hanh dong bi chot quyen tu choi bang UnauthorizedAccessException tieng Viet (loi khac / khong loi deu la that bai)
    private static void BiTuChoiQuyen(Action hanhDong)
    {
        try { hanhDong(); }
        catch (UnauthorizedAccessException ex) { True(ex.Message.Contains("quyền") || ex.Message.Contains("đăng nhập")); return; }
        throw new Exception("Expected UnauthorizedAccessException");
    }

    // TV1: danh sach ham ghi Desktop da gan chot quyen: ten, nhom chuc nang can co, loi goi voi tham so gia (chot nem truoc khi cham CSDL nen tham so khong duoc dung)
    private static List<(string Ten, ChucNang Quyen, Action Goi)> HamGhiCoChotP8() =>
    [
        ("NhanVien.Them", ChucNang.NhanVienTaiKhoan, () => new NhanVienRepository().Them(new NhanVien())),
        ("NhanVien.Sua", ChucNang.NhanVienTaiKhoan, () => new NhanVienRepository().Sua(new NhanVien())),
        ("NhanVien.Xoa", ChucNang.NhanVienTaiKhoan, () => new NhanVienRepository().Xoa(1)),
        ("TaiKhoan.Them", ChucNang.NhanVienTaiKhoan, () => new TaiKhoanRepository().Them(new TaiKhoan(), "x")),
        ("TaiKhoan.DoiVaiTro", ChucNang.NhanVienTaiKhoan, () => new TaiKhoanRepository().DoiVaiTro(1, VaiTro.Admin)),
        ("TaiKhoan.DoiTrangThai", ChucNang.NhanVienTaiKhoan, () => new TaiKhoanRepository().DoiTrangThai(1, false)),
        ("TaiKhoan.DatMatKhau", ChucNang.NhanVienTaiKhoan, () => new TaiKhoanRepository().DatMatKhau(1, "x")),
        ("NhaCungCap.Them", ChucNang.NhaCungCapPhieuNhap, () => new NhaCungCapRepository().Them(new NhaCungCap())),
        ("NhaCungCap.Sua", ChucNang.NhaCungCapPhieuNhap, () => new NhaCungCapRepository().Sua(new NhaCungCap())),
        ("NhaCungCap.Xoa", ChucNang.NhaCungCapPhieuNhap, () => new NhaCungCapRepository().Xoa(1)),
        ("PhieuNhap.Them", ChucNang.NhaCungCapPhieuNhap, () => new PhieuNhapRepository().Them(new PhieuNhap(), new List<ChiTietPhieuNhap>())),
        ("NhapSanPham.ThemMoi", ChucNang.SanPhamDanhMucKhuyenMai, () => new NhapSanPhamRepository().ThemMoi(new List<SanPhamNhap>())),
        ("SanPham.Luu", ChucNang.SanPhamDanhMucKhuyenMai, () => new SanPhamRepository().Luu(new SanPham())),
        ("SanPham.NgungBan", ChucNang.SanPhamDanhMucKhuyenMai, () => new SanPhamRepository().NgungBan(1)),
        ("DanhMuc.Luu", ChucNang.SanPhamDanhMucKhuyenMai, () => new DanhMucRepository().Luu(new DanhMuc())),
        ("DanhMuc.Xoa", ChucNang.SanPhamDanhMucKhuyenMai, () => new DanhMucRepository().Xoa(1)),
        ("KhuyenMai.Luu", ChucNang.SanPhamDanhMucKhuyenMai, () => new KhuyenMaiQuanLyRepository().Luu(null!, null!)),
        ("KhuyenMai.DatTrangThai", ChucNang.SanPhamDanhMucKhuyenMai, () => new KhuyenMaiQuanLyRepository().DatTrangThai(1, true)),
        ("KhuyenMai.Xoa", ChucNang.SanPhamDanhMucKhuyenMai, () => new KhuyenMaiQuanLyRepository().Xoa(1)),
        ("HoaDon.ChuyenTrangThai", ChucNang.DonHangPOS, () => new HoaDonRepository().ChuyenTrangThai(1, "Chờ xác nhận", "Đã xác nhận")),
        ("HoaDon.ThanhToanPOS(rows)", ChucNang.DonHangPOS, () => new HoaDonRepository().ThanhToanPOS(1, new List<ChiTietHoaDon>(), 0m, Guid.NewGuid())),
        ("HoaDon.ThanhToanPOS(quote)", ChucNang.DonHangPOS, () => new HoaDonRepository().ThanhToanPOS(1, new KetQuaGioHang(), 0m, Guid.NewGuid())),
        ("KhachHang.DatTrangThai", ChucNang.DonHangPOS, () => new KhachHangRepository().DatTrangThai(1, false)),
        ("DanhGia.CapNhatTrangThai", ChucNang.ThongKeBinhLuan, () => new DanhGiaRepository().CapNhatTrangThai(1, "Đã duyệt", DateTime.Now)),
        ("SaoLuu.SaoLuu", ChucNang.SaoLuuPhucHoi, () => new SaoLuuRepository().SaoLuu("")),
        ("SaoLuu.PhucHoi", ChucNang.SaoLuuPhucHoi, () => new SaoLuuRepository().PhucHoi("")),
    ];

    // TV1: unit khong can CSDL: chot YeuCau theo ma tran vai tro; moi ham ghi bi tu choi truoc khi cham CSDL; Web khong di qua chot
    private static void PhanQuyenP8Unit()
    {
        Test("U70 SEC-04 KiemTraQuyen.YeuCau khop PhanQuyen.CoQuyen cho moi vai tro x chuc nang; chua dang nhap bi tu choi", () =>
        {
            var cu = (PhienDangNhap.MaTK, PhienDangNhap.MaNV, PhienDangNhap.TenDangNhap, PhienDangNhap.HoTen, PhienDangNhap.VaiTro);
            try
            {
                foreach (var vt in new[] { VaiTro.Admin, VaiTro.QuanLy, VaiTro.NhanVien, VaiTro.Kho, "KHONGCO" })
                    foreach (var cn in Enum.GetValues<ChucNang>())
                    {
                        PhienDangNhap.BatDau(901, 1, "p8", "P8", vt);
                        if (PhanQuyen.CoQuyen(vt, cn)) KiemTraQuyen.YeuCau(cn);
                        else BiTuChoiQuyen(() => KiemTraQuyen.YeuCau(cn));
                    }
                PhienDangNhap.DangXuat();
                foreach (var cn in Enum.GetValues<ChucNang>()) BiTuChoiQuyen(() => KiemTraQuyen.YeuCau(cn));
            }
            finally { PhienDangNhap.BatDau(cu.MaTK, cu.MaNV, cu.TenDangNhap, cu.HoTen, cu.VaiTro); }
        });

        Test("U71 SEC-04 moi ham ghi Desktop bi tu choi (UnauthorizedAccessException) khi vai tro khong du quyen hoac chua dang nhap, truoc khi cham CSDL", () =>
        {
            var cu = (PhienDangNhap.MaTK, PhienDangNhap.MaNV, PhienDangNhap.TenDangNhap, PhienDangNhap.HoTen, PhienDangNhap.VaiTro);
            try
            {
                foreach (var (ten, quyen, goi) in HamGhiCoChotP8())
                {
                    PhienDangNhap.DangXuat();
                    try { BiTuChoiQuyen(goi); } catch (Exception ex) { throw new Exception($"{ten} (chua dang nhap): {ex.Message}"); }
                    foreach (var vt in new[] { VaiTro.Admin, VaiTro.QuanLy, VaiTro.NhanVien, VaiTro.Kho })
                    {
                        if (PhanQuyen.CoQuyen(vt, quyen)) continue;   // vai tro du quyen se cham CSDL that: kiem o phan tich hop
                        PhienDangNhap.BatDau(901, 1, "p8", "P8", vt);
                        try { BiTuChoiQuyen(goi); } catch (Exception ex) { throw new Exception($"{ten} ({vt}): {ex.Message}"); }
                    }
                }
            }
            finally { PhienDangNhap.BatDau(cu.MaTK, cu.MaNV, cu.TenDangNhap, cu.HoTen, cu.VaiTro); }
        });

        Test("U72 SEC-04 thong bao thieu quyen hien nguyen van tieng Viet qua LoiCsdl; Web khong goi chot (khach khong co phien nhan vien)", () =>
        {
            Eq("Vai trò Nhân viên không có quyền thực hiện thao tác này.",
               LoiCsdl.ThongBao(new UnauthorizedAccessException("Vai trò Nhân viên không có quyền thực hiện thao tác này.")));
            foreach (var f in Directory.GetFiles(Path.Combine(root, "BadmintonShop.Web"), "*.*", SearchOption.AllDirectories)
                         .Where(f => (f.EndsWith(".cs") || f.EndsWith(".cshtml")) && !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)))
                True(!File.ReadAllText(f).Contains("KiemTraQuyen"));
        });

        Test("U73 CDX-12 duyet danh gia co dieu kien 'Cho duyet' + NgayDanhGia da xem trong UPDATE; form truyen ban da xem va bao xung dot", () =>
        {
            var repo = File.ReadAllText(Path.Combine(root, "BadmintonShop.Core", "DataAccess", "DanhGiaRepository.cs"));
            True(repo.Contains("AND TrangThai = N'Chờ duyệt'") && repo.Contains("AND NgayDanhGia = @ngayDaXem"));
            True(repo.Contains("Đánh giá đã thay đổi hoặc đã được xử lý, vui lòng tải lại"));
            var form = File.ReadAllText(Path.Combine(root, "BadmintonShop.Desktop", "FrmQuanLyDanhGia.cs"));
            True(form.Contains("_repository.CapNhatTrangThai(d.MaDG, trangThaiMoi, d.NgayDanhGia)") && form.Contains("DanhGiaRepository.ThongBaoXungDot"));
            True(form.IndexOf("TaiDanhSach();", form.IndexOf("ThongBaoXungDot", StringComparison.Ordinal), StringComparison.Ordinal) > 0);   // tai lai luoi sau khi bao xung dot
        });

        Test("U74 SEC-04 tu choi tu doi khi thieu phien hoac khac tai khoan; Nhan vien khong duoc dat lai mat khau", () =>
        {
            var repo = new TaiKhoanRepository();
            VoiVaiTroP8(VaiTro.NhanVien, () =>
            {
                BiTuChoiQuyen(() => repo.DoiMatKhau(PhienDangNhap.MaTK + 1, "P8@pass123", "P8@pass456"));
                BiTuChoiQuyen(() => repo.DatMatKhau(PhienDangNhap.MaTK, "P8@pass456"));
                PhienDangNhap.DangXuat();
                BiTuChoiQuyen(() => repo.DoiMatKhau(PhienDangNhap.MaTK, "P8@pass123", "P8@pass456"));
            });
        });
    }

    // TV1: integration (CSDL test rieng): chot quyen tren du lieu that (tu choi thi du lieu khong doi, du quyen thi chay) + duyet danh gia voi phien ban cu
    private static void PhanQuyenP8Checks()
    {
        if (!new SqlConnectionStringBuilder(DbHelper.ConnectionString).InitialCatalog.StartsWith("BadmintonShop_SV4_Test_", StringComparison.Ordinal)) throw new InvalidOperationException("Test database required.");
        // TV1: tao nhan vien that (phien Admin cua harness) de co du lieu kiem tra
        int NhanVienMoi(string ten) => new NhanVienRepository().Them(new NhanVien { HoTen = ten, ChucVu = "P8", NgayVaoLam = DateTime.Today });
        // TV1: tao tai khoan that cho nhan vien, tra ve MaTK
        int TaiKhoanMoi(int maNV, string vaiTro) => new TaiKhoanRepository().Them(new TaiKhoan { TenDangNhap = "p8_" + Guid.NewGuid().ToString("N")[..8], VaiTro = vaiTro, MaNV = maNV, TrangThai = true }, "P8@pass123");
        // TV1: chup nhanh so dong cac bang bi chot quyen bao ve de so sanh truoc / sau khi bi tu choi
        string Chup() => string.Join("|", new[] { "NhaCungCap", "NhanVien", "TaiKhoan", "SanPham", "DanhMuc", "PhieuNhap", "CTKM", "HoaDon" }.Select(b => Dem("SELECT COUNT(*) FROM " + b)))
                       + "|" + string.Join(",", DbHelper.ExecuteQuery("SELECT CONCAT(MaSP,':',DonGiaBan,':',SoLuongTon,':',TrangThai) AS v FROM SanPham ORDER BY MaSP").AsEnumerable().Select(r => r.Field<string>("v")))
                       + "|" + string.Join(",", DbHelper.ExecuteQuery("SELECT CONCAT(MaTK,':',VaiTro,':',CAST(TrangThai AS int),':',MatKhau) AS v FROM TaiKhoan ORDER BY MaTK").AsEnumerable().Select(r => r.Field<string>("v")))
                       + "|" + string.Join(",", DbHelper.ExecuteQuery("SELECT CONCAT(MaDM,':',TenDanhMuc) AS v FROM DanhMuc ORDER BY MaDM").AsEnumerable().Select(r => r.Field<string>("v")))
                       + "|" + string.Join(",", DbHelper.ExecuteQuery("SELECT CONCAT(MaCTKM,':',CAST(TrangThai AS int)) AS v FROM CTKM ORDER BY MaCTKM").AsEnumerable().Select(r => r.Field<string>("v")));

        Test("S70 SEC-04 NV ban hang goi truc tiep ham quan ly cua Core: bi tu choi, du lieu khong doi", () =>
        {
            int nvMoi = NhanVienMoi("P8 nv"), maTK = TaiKhoanMoi(nvMoi, VaiTro.NhanVien), sp = Product(100, 5), km = Offer("SANPHAM", 10, sp1);
            var truoc = Chup();
            VoiVaiTroP8(VaiTro.NhanVien, () =>
            {
                BiTuChoiQuyen(() => new NhaCungCapRepository().Them(new NhaCungCap { TenNCC = "P8 NCC" }));
                BiTuChoiQuyen(() => new NhaCungCapRepository().Xoa(ncc));
                BiTuChoiQuyen(() => new NhanVienRepository().Them(new NhanVien { HoTen = "P8 x", ChucVu = "x" }));
                BiTuChoiQuyen(() => new NhanVienRepository().Xoa(nvMoi));
                BiTuChoiQuyen(() => new TaiKhoanRepository().DoiVaiTro(maTK, VaiTro.Admin));
                BiTuChoiQuyen(() => new TaiKhoanRepository().DoiTrangThai(maTK, false));
                BiTuChoiQuyen(() => new TaiKhoanRepository().DatMatKhau(maTK, "Hacker@123"));
                BiTuChoiQuyen(() => new TaiKhoanRepository().Them(new TaiKhoan { TenDangNhap = "p8_hack", VaiTro = VaiTro.Admin, MaNV = nvMoi, TrangThai = true }, "P8@pass123"));
                BiTuChoiQuyen(() => new SanPhamRepository().NgungBan(sp));
                BiTuChoiQuyen(() => { var p = new SanPhamRepository().LayTheoMa(sp)!; p.DonGiaBan = 1; new SanPhamRepository().Luu(p); });
                BiTuChoiQuyen(() => new DanhMucRepository().Luu(new DanhMuc { MaDM = dm2, TenDanhMuc = "P8 doi ten" }));
                BiTuChoiQuyen(() => new KhuyenMaiQuanLyRepository().DatTrangThai(km, false));
                BiTuChoiQuyen(() => new KhuyenMaiQuanLyRepository().Xoa(km));
                BiTuChoiQuyen(() => new PhieuNhapRepository().Them(new PhieuNhap { MaNV = nv, MaNCC = ncc }, [new ChiTietPhieuNhap { MaSP = sp, SoLuong = 50, DonGia = 1 }]));
                BiTuChoiQuyen(() => new SaoLuuRepository().SaoLuu(output));
                BiTuChoiQuyen(() => new SaoLuuRepository().PhucHoi(Path.Combine(output, "khong-co.bak")));
            });
            Eq(truoc, Chup());
        });

        Test("S71 SEC-04 NV ban hang van thao tac duoc phan cua minh (POS, doi trang thai don, khoa khach); Kho bi tu choi POS / don / khach, du lieu khong doi", () =>
        {
            ResetOffers();   // tat khuyen mai tu cac bo kiem tra truoc de gia POS = gia niem yet
            int sp = Product(100, 5), kh = Convert.ToInt32(DbHelper.ExecuteScalar("INSERT KhachHang(HoTen,Email,MatKhau) VALUES(N'P8 kh',@e,'x');SELECT CAST(SCOPE_IDENTITY() AS int)", new SqlParameter("@e", Guid.NewGuid().ToString("N") + "@example.invalid")));
            var hd = new HoaDonRepository();
            var dong = new[] { new ChiTietHoaDon { MaSP = sp, SoLuong = 1, DonGia = 100 } };
            int maHD = 0;
            VoiVaiTroP8(VaiTro.NhanVien, () =>
            {
                maHD = hd.ThanhToanPOS(nv, dong, 100, Guid.NewGuid());
                True(maHD > 0);
                True(new KhachHangRepository().DatTrangThai(kh, false));
            });
            var truoc = Chup();
            VoiVaiTroP8(VaiTro.Kho, () =>
            {
                BiTuChoiQuyen(() => hd.ThanhToanPOS(nv, dong, 100, Guid.NewGuid()));
                BiTuChoiQuyen(() => hd.ThanhToanPOS(nv, new KetQuaGioHang(), 100, Guid.NewGuid()));
                BiTuChoiQuyen(() => hd.ChuyenTrangThai(maHD, "Chờ xác nhận", "Đã hủy", "P8"));
                BiTuChoiQuyen(() => new KhachHangRepository().DatTrangThai(kh, true));
                BiTuChoiQuyen(() => new SanPhamRepository().NgungBan(sp));
                BiTuChoiQuyen(() => new KhuyenMaiQuanLyRepository().DatTrangThai(1, false));
            });
            Eq(truoc, Chup());
            Eq(0, Dem("SELECT CAST(TrangThai AS int) FROM KhachHang WHERE MaKH=@k", new SqlParameter("@k", kh)));   // Kho khong mo khoa lai duoc
        });

        Test("S72 SEC-04 Quan ly: duoc ghi san pham / danh muc / khuyen mai / NCC / phieu nhap, bi tu choi nhan vien-tai khoan va sao luu; Admin duoc nhan vien-tai khoan; Kho duoc NCC + phieu nhap", () =>
        {
            int nvMoi = NhanVienMoi("P8 nv2"), maTK = TaiKhoanMoi(nvMoi, VaiTro.NhanVien), sp = Product(100, 0), km = Offer("SANPHAM", 10, sp1);
            VoiVaiTroP8(VaiTro.QuanLy, () =>
            {
                var sr = new SanPhamRepository();
                var p = sr.LayTheoMa(sp)!; p.DonGiaBan = 120; sr.Luu(p); Eq(120m, sr.LayTheoMa(sp)!.DonGiaBan);
                var dmr = new DanhMucRepository(); int dm = dmr.Luu(new DanhMuc { TenDanhMuc = "P8 DM " + Guid.NewGuid().ToString("N")[..6] }); dmr.Xoa(dm);
                new KhuyenMaiQuanLyRepository().DatTrangThai(km, false); Eq(0, Dem("SELECT CAST(TrangThai AS int) FROM CTKM WHERE MaCTKM=@m", new SqlParameter("@m", km)));
                int n = new NhaCungCapRepository().Them(new NhaCungCap { TenNCC = "P8 NCC " + Guid.NewGuid().ToString("N")[..6] }); True(new NhaCungCapRepository().Xoa(n));
                new PhieuNhapRepository().Them(new PhieuNhap { MaNV = nv, MaNCC = ncc }, [new ChiTietPhieuNhap { MaSP = sp, SoLuong = 7, DonGia = 1 }]); Eq(7, Dem("SELECT SoLuongTon FROM SanPham WHERE MaSP=@m", new SqlParameter("@m", sp)));
                BiTuChoiQuyen(() => new NhanVienRepository().Them(new NhanVien { HoTen = "P8 q", ChucVu = "x" }));
                BiTuChoiQuyen(() => new TaiKhoanRepository().DoiVaiTro(maTK, VaiTro.Admin));
                BiTuChoiQuyen(() => new SaoLuuRepository().SaoLuu(output));
            });
            Eq(VaiTro.NhanVien, new TaiKhoanRepository().LayTheoMa(maTK)!.VaiTro);
            VoiVaiTroP8(VaiTro.Admin, () =>
            {
                True(new TaiKhoanRepository().DoiVaiTro(maTK, VaiTro.QuanLy)); Eq(VaiTro.QuanLy, new TaiKhoanRepository().LayTheoMa(maTK)!.VaiTro);
                True(new TaiKhoanRepository().DoiTrangThai(maTK, false));
                True(new NhanVienRepository().Sua(new NhanVien { MaNV = nvMoi, HoTen = "P8 nv2 sua", ChucVu = "P8", NgayVaoLam = DateTime.Today }));
            });
            int sp3 = Product(100, 0);
            VoiVaiTroP8(VaiTro.Kho, () =>
            {
                int n = new NhaCungCapRepository().Them(new NhaCungCap { TenNCC = "P8 NCC kho " + Guid.NewGuid().ToString("N")[..6] }); True(new NhaCungCapRepository().Xoa(n));
                new PhieuNhapRepository().Them(new PhieuNhap { MaNV = nv, MaNCC = ncc }, [new ChiTietPhieuNhap { MaSP = sp3, SoLuong = 3, DonGia = 1 }]); Eq(3, Dem("SELECT SoLuongTon FROM SanPham WHERE MaSP=@m", new SqlParameter("@m", sp3)));
                BiTuChoiQuyen(() => new SanPhamRepository().NgungBan(sp3));
            });
        });

        Test("S73 SEC-04 chua dang nhap (khong co phien) goi ham ghi: bi tu choi, du lieu khong doi", () =>
        {
            int sp = Product(100, 2);
            var truoc = Chup();
            var cu = (PhienDangNhap.MaTK, PhienDangNhap.MaNV, PhienDangNhap.TenDangNhap, PhienDangNhap.HoTen, PhienDangNhap.VaiTro);
            try
            {
                PhienDangNhap.DangXuat();
                BiTuChoiQuyen(() => new SanPhamRepository().NgungBan(sp));
                BiTuChoiQuyen(() => new NhaCungCapRepository().Them(new NhaCungCap { TenNCC = "P8 vo danh" }));
                BiTuChoiQuyen(() => new HoaDonRepository().ThanhToanPOS(nv, new[] { new ChiTietHoaDon { MaSP = sp, SoLuong = 1, DonGia = 100 } }, 100, Guid.NewGuid()));
            }
            finally { PhienDangNhap.BatDau(cu.MaTK, cu.MaNV, cu.TenDangNhap, cu.HoTen, cu.VaiTro); }
            Eq(truoc, Chup());
        });

        Test("S74 CDX-12 duyet danh gia voi NgayDanhGia cu (khach da sua): 0 dong, van 'Cho duyet'; duyet dung phien ban moi: 'Da duyet'; da xu ly roi thi xung dot", () =>
        {
            int sp = Product(100, 0);
            int KhachMoi(string ten) => Convert.ToInt32(DbHelper.ExecuteScalar("INSERT KhachHang(HoTen,Email,MatKhau) VALUES(@n,@e,'x');SELECT CAST(SCOPE_IDENTITY() AS int)", new SqlParameter("@n", ten), new SqlParameter("@e", Guid.NewGuid().ToString("N") + "@example.invalid")));
            // TV1: chen danh gia Cho duyet cho khach, tra ve (MaDG, NgayDanhGia admin nhin thay luc tai danh sach)
            (int Ma, DateTime Ngay) Seed(int kh, string noiDung)
            {
                DbHelper.ExecuteNonQuery("INSERT DanhGiaSanPham(MaSP,MaKH,SoSao,NoiDung,TrangThai) VALUES(@p,@k,5,@t,N'Chờ duyệt')", new SqlParameter("@p", sp), new SqlParameter("@k", kh), new SqlParameter("@t", noiDung));
                var d = new DanhGiaRepository().LayCuaKhach(kh, sp)!; return (d.MaDG, d.NgayDanhGia);
            }
            // TV1: doc trang thai hien tai cua danh gia
            string TrangThai(int ma) => (string)DbHelper.ExecuteScalar("SELECT TrangThai FROM DanhGiaSanPham WHERE MaDG=@m", new SqlParameter("@m", ma))!;
            var repo = new DanhGiaRepository();
            VoiVaiTroP8(VaiTro.QuanLy, () =>
            {
                // admin tai danh sach (thay ban cu), khach sua danh gia (ngay doi, ve Cho duyet), admin bam duyet ban cu
                int kh1 = KhachMoi("DG p8 1"); var (ma1, ngayCu) = Seed(kh1, "ban cu");
                Thread.Sleep(60);
                repo.SuaDanhGia(sp, kh1, 3, "ban khach vua sua");
                var ngayMoi = repo.LayCuaKhach(kh1, sp)!.NgayDanhGia; True(ngayMoi > ngayCu);
                True(!repo.CapNhatTrangThai(ma1, "Đã duyệt", ngayCu));
                Eq("Chờ duyệt", TrangThai(ma1));
                True(!repo.CapNhatTrangThai(ma1, "Từ chối", ngayCu));
                Eq("Chờ duyệt", TrangThai(ma1));
                // tai lai: thay ban moi, duyet dung phien ban -> thanh cong
                True(repo.CapNhatTrangThai(ma1, "Đã duyệt", ngayMoi));
                Eq("Đã duyệt", TrangThai(ma1));
                // admin thu 2 voi danh sach cu: danh gia da xu ly roi thi khong ghi de
                True(!repo.CapNhatTrangThai(ma1, "Từ chối", ngayMoi));
                Eq("Đã duyệt", TrangThai(ma1));
                // tu choi dung phien ban
                int kh2 = KhachMoi("DG p8 2"); var (ma2, ngay2) = Seed(kh2, "se bi tu choi");
                True(repo.CapNhatTrangThai(ma2, "Từ chối", ngay2)); Eq("Từ chối", TrangThai(ma2));
                Reject(() => repo.CapNhatTrangThai(ma2, "Chờ duyệt", ngay2));
            });
            VoiVaiTroP8(VaiTro.NhanVien, () =>
            {
                int kh3 = KhachMoi("DG p8 3"); var (ma3, ngay3) = Seed(kh3, "nv khong duoc duyet");
                BiTuChoiQuyen(() => repo.CapNhatTrangThai(ma3, "Đã duyệt", ngay3));
                Eq("Chờ duyệt", TrangThai(ma3));
            });
        });

        Test("S75 SEC-04 Nhan vien, Quan ly va Kho tu doi mat khau va dang nhap lai; khong duoc doi ho tai khoan khac", () =>
        {
            const string matKhauCu = "P8@pass123", matKhauMoi = "P8@pass456";
            var repo = new TaiKhoanRepository();
            VoiAdminTest(() =>
            {
                int maKhac = TaiKhoanMoi(NhanVienMoi("P8 tai khoan khac"), VaiTro.NhanVien);
                var hashKhac = repo.LayTheoMa(maKhac)!.MatKhau;
                var taiKhoan = new[] { VaiTro.NhanVien, VaiTro.QuanLy, VaiTro.Kho }
                    .Select(vaiTro => repo.LayTheoMa(TaiKhoanMoi(NhanVienMoi("P8 " + vaiTro), vaiTro))!)
                    .ToArray();

                foreach (var tk in taiKhoan)
                {
                    Eq(KetQuaDangNhap.ThanhCong, repo.DangNhap(tk.TenDangNhap, matKhauCu));
                    Eq(tk.MaTK, PhienDangNhap.MaTK);
                    Eq(tk.VaiTro, PhienDangNhap.VaiTro);
                    BiTuChoiQuyen(() => repo.DoiMatKhau(maKhac, matKhauCu, matKhauMoi));
                    if (tk.VaiTro == VaiTro.NhanVien)
                        BiTuChoiQuyen(() => repo.DatMatKhau(maKhac, matKhauMoi));

                    try
                    {
                        repo.DoiMatKhau(tk.MaTK, "P8@sai123", matKhauMoi);
                        throw new InvalidOperationException("Expected ArgumentException for incorrect current password");
                    }
                    catch (ArgumentException ex) { Eq("Mật khẩu hiện tại không đúng.", ex.Message); }
                    Eq(tk.MatKhau, repo.LayTheoMa(tk.MaTK)!.MatKhau);

                    True(repo.DoiMatKhau(tk.MaTK, matKhauCu, matKhauMoi));
                    PhienDangNhap.DangXuat();
                    Eq(KetQuaDangNhap.SaiThongTin, repo.DangNhap(tk.TenDangNhap, matKhauCu));
                    Eq(KetQuaDangNhap.ThanhCong, repo.DangNhap(tk.TenDangNhap, matKhauMoi));
                    Eq(tk.MaTK, PhienDangNhap.MaTK);
                }

                Eq(hashKhac, repo.LayTheoMa(maKhac)!.MatKhau);
            });
        });

        Test("S76 employee locked after sign-in cannot change password", () =>
        {
            const string matKhauCu = "P8@pass123", matKhauMoi = "P8@pass456";
            var repo = new TaiKhoanRepository();
            VoiAdminTest(() =>
            {
                var tk = repo.LayTheoMa(TaiKhoanMoi(NhanVienMoi("P8 phiên bị khóa"), VaiTro.NhanVien))!;
                Eq(KetQuaDangNhap.ThanhCong, repo.DangNhap(tk.TenDangNhap, matKhauCu));
                VoiAdminTest(() => True(repo.DoiTrangThai(tk.MaTK, false)));
                Eq(tk.MaTK, PhienDangNhap.MaTK);

                try
                {
                    repo.DoiMatKhau(tk.MaTK, matKhauCu, matKhauMoi);
                    throw new InvalidOperationException("Expected locked account rejection");
                }
                catch (UnauthorizedAccessException ex)
                {
                    True(ex.Message.StartsWith("Tài khoản đã bị khóa", StringComparison.Ordinal));
                }

                Eq(tk.MatKhau, repo.LayTheoMa(tk.MaTK)!.MatKhau);
            });
        });
    }
}
